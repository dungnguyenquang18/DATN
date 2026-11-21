using ART.BE.Shared.Exceptions;
using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.BL.IdentityContext.Requests;
using ART.BE.BL.IdentityContext.Utils;
using ART.BE.BL.ResourceContext.Services;
using ART.BE.BL.SystemContext.Services;
using ART.BE.Shared.Utils;
using Mapster;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace ART.BE.BL.IdentityContext.Services.Impl
{
    public class UserService : CRUDService<User>, IUserService
    {
        private readonly ITokenService _tokenService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IFileService _fileService;
        private readonly IMailService _mailService;
        private readonly ISettingService _settingService;
        private readonly ICacheService _cache;

        // Khóa tạm tài khoản khi đăng nhập sai liên tiếp (đếm theo tên đăng nhập, lưu cache dùng chung giữa các instance)
        private const int MaxLoginFailures = 5;
        private static readonly TimeSpan LoginLockWindow = TimeSpan.FromMinutes(15);
        private static string LoginFailKey(string account) => $"login:fail:{account.ToLowerInvariant()}";

        public UserService(
            ILoggerFactory loggerFactory,
            IUnitOfWork unitOfWork,
            ITokenService tokenService,
            IHttpContextAccessor httpContextAccessor,
            IFileService fileService,
            IMailService mailService,
            ISettingService settingService,
            ICacheService cache) : base(loggerFactory, unitOfWork)
        {
            _tokenService = tokenService;
            _httpContextAccessor = httpContextAccessor;
            _fileService = fileService;
            _mailService = mailService;
            _settingService = settingService;
            _cache = cache;
        }

        public async Task AssignRoleAsync(Guid userId, RoleName roleName)
        {
            var user = await _unitOfWork.Repository<User>().GetFirstAsync(u => u.GuidId == userId);
            if (user == null)
            {
                throw CustomException.NotFound("Người dùng không tồn tại");
            }

            user.RoleId = await GetRoleIdFromName(roleName);
            await _unitOfWork.SaveChangesAsync();
        }

        public async Task ChangePasswordAsync(Guid userId, UserChangePasswordRequest request)
        {
            var userRepo = _unitOfWork.Repository<User>();
            var user = await userRepo.GetFirstAsync(u => u.GuidId == userId);
            if (user == null)
            {
                throw CustomException.NotFound("Người dùng không tồn tại");
            }
            if (StringUtil.HashPassword(request.CurrentPass) != user.PasswordHash)
            {
                throw CustomException.BadRequest("Mật khẩu cũ không đúng");
            }

            user.PasswordHash = StringUtil.HashPassword(request.NewPass);
            userRepo.Update(user);
            await _unitOfWork.SaveChangesAsync();
        }

        public async Task<UserLoginSessionInfoDto> GetLoginSessionInfoAsync(Guid userId)
        {
            var userRepo = _unitOfWork.Repository<User>();
            var user = await userRepo.GetFirstAsync(u => u.GuidId == userId, includes: u => u.Role);

            if (user is null)
            {
                throw CustomException.NotFound("Không tìm thấy thông tin người dùng.");
            }

            if (user.IsLocked)
            {
                throw CustomException.Forbidden("Tài khoản của bạn đã bị khóa.");
            }

            var roleName = user.Role?.RoleName ?? RoleName.User.ToString();
            List<string> roles = [roleName];

            return new UserLoginSessionInfoDto
            {
                Id = user.GuidId,
                FirstName = user.FirstName,
                LastName = user.LastName,
                UserName = user.UserName,
                Email = user.Email,
                AvatarImageUrl = string.Empty,
                Roles = roles.ToArray(),
                Token = null
            };
        }

        public Guid? GetUserIdFromClaimsPrincipal(ClaimsPrincipal principal)
        {
            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(userIdClaim, out var userId))
            {
                return userId;
            }
            return null;
        }

        public async Task InitDefaultAsync()
        {
            try
            {
                await _unitOfWork.BeginTransactionAsync();
                var roleRepo = _unitOfWork.Repository<Role>();

                // Khởi tạo roles mặc định
                RoleName[] roles = [RoleName.Admin, RoleName.User, RoleName.Noc];
                foreach (RoleName role in roles)
                {
                    var roleNameStr = role.ToString();
                    if (!await roleRepo.ExistsAsync(e => e.RoleName == roleNameStr))
                    {
                        roleRepo.Add(new Role
                        {
                            RoleName = roleNameStr,
                            Description = role.ToDesc()
                        });
                    }
                }
                await _unitOfWork.SaveChangesAsync();

                // Khởi tạo tài khoản admin mặc định
                var userRepo = _unitOfWork.Repository<User>();
                var adminRole = await roleRepo.GetFirstAsync(e => e.RoleName == RoleName.Admin.ToString());
                if (adminRole != null && !await userRepo.ExistsAsync(e => e.UserName == "admin"))
                {
                    var admin = new User()
                    {
                        GuidId = Guid.NewGuid(),
                        FirstName = "Admin",
                        LastName = "System",
                        Email = EnvUtil.Get(EnvNames.BASE_ADMIN_EMAIL),
                        UserName = "admin",
                        PasswordHash = StringUtil.HashPassword(EnvUtil.Get(EnvNames.BASE_ADMIN_PASSWORD)),
                        IsEmailActived = true,
                        IsLocked = false,
                        Gender = Gender.Male,
                        RoleId = adminRole.Id,
                        AvatarUrl = null,
                        AvatarImageId = null,
                    };

                    userRepo.Add(admin);
                }

                await _unitOfWork.CommitTransactionAsync();
                _logger.LogInformation("Khởi tạo dữ liệu mặc định Identity thành công");
            }
            catch (Exception ex)
            {
                _logger.LogError("Khởi tạo dữ liệu mặc định thất bại: " + ex.Message);
                await _unitOfWork.RollbackTransactionAsync();
            }
        }

        public async Task<UserLoginSessionInfoDto> RefreshTokenAsync(string? refreshToken, string? accessToken)
        {
            if (string.IsNullOrEmpty(refreshToken))
            {
                throw CustomException.Unauthorized("Không tìm thấy Refresh token trong Cookie.");
            }

            string? userIdClaim = null;
            if (!string.IsNullOrEmpty(accessToken))
            {
                var principal = await _tokenService.ValidateAccessTokenAsync(accessToken);
                userIdClaim = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            }

            // Nếu access_token bị thiếu hoặc hết hạn bị browser xóa cookie, tra cứu qua refresh_token
            if (string.IsNullOrEmpty(userIdClaim))
            {
                userIdClaim = await _tokenService.GetUserIdByRefreshTokenAsync(refreshToken);
            }

            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            {
                throw CustomException.Unauthorized("Thông tin người dùng trong token không hợp lệ.");
            }

            var isValid = await _tokenService.ValidateRefreshTokenAsync(userIdClaim, refreshToken);
            if (!isValid)
            {
                throw CustomException.Unauthorized("Refresh token không hợp lệ hoặc đã hết hạn.");
            }

            var userRepo = _unitOfWork.Repository<User>();
            var user = await userRepo.GetFirstAsync(u => u.GuidId == userId, includes: u => u.Role);

            if (user == null)
            {
                throw CustomException.Unauthorized("Không tìm thấy thông tin người dùng.");
            }

            if (user.IsLocked)
            {
                throw CustomException.Forbidden("Tài khoản của bạn đã bị khóa.");
            }

            var roleName = user.Role?.RoleName ?? RoleName.User.ToString();
            List<string> roles = [roleName];

            var token = await _tokenService.IssueToken(user, roles, isLogin: false);

            return new UserLoginSessionInfoDto
            {
                Id = user.GuidId,
                FirstName = user.FirstName,
                LastName = user.LastName,
                UserName = user.UserName,
                Email = user.Email,
                AvatarImageUrl = string.Empty,
                Roles = roles.ToArray(),
                Token = token
            };
        }

        public async Task<UserLoginSessionInfoDto> SignInAsync(UserSignInRequest request)
        {
            var userRepo = _unitOfWork.Repository<User>();
            var account = request.Account.Trim();

            var failKey = LoginFailKey(account);
            var (_, failCount) = await _cache.GetAsync<int>(failKey);
            if (failCount >= MaxLoginFailures)
            {
                throw CustomException.Forbidden($"Đăng nhập sai quá {MaxLoginFailures} lần. Vui lòng thử lại sau {(int)LoginLockWindow.TotalMinutes} phút.");
            }

            var user = await userRepo.GetFirstAsync(
                u => u.UserName == account || u.Email == account,
                includes: u => u.Role
            );

            // Không tiết lộ tài khoản có tồn tại hay không: cùng một thông báo cho "sai tên" và "sai mật khẩu"
            var passwordHash = StringUtil.HashPassword(request.Password);
            if (user is null || user.PasswordHash != passwordHash)
            {
                await _cache.SetAsync(failKey, failCount + 1, LoginLockWindow);
                throw CustomException.BadRequest("Tên đăng nhập hoặc mật khẩu không chính xác.");
            }

            if (user.IsLocked)
            {
                throw CustomException.Forbidden("Tài khoản của bạn đã bị khóa, không thể đăng nhập.");
            }

            await _cache.RemoveAsync(failKey);

            var roleName = user.Role?.RoleName ?? RoleName.User.ToString();
            List<string> roles = [roleName];

            var token = await _tokenService.IssueToken(user, roles, isLogin: true);

            _logger.LogInformation($"User {user.UserName} đã đăng nhập.");

            return new UserLoginSessionInfoDto
            {
                Id = user.GuidId,
                FirstName = user.FirstName,
                LastName = user.LastName,
                UserName = user.UserName,
                Email = user.Email,
                AvatarImageUrl = string.Empty,
                Roles = roles.ToArray(),
                Token = token
            };
        }

        public async Task SignOutAsync(string? accessToken)
        {
            if (!string.IsNullOrEmpty(accessToken))
            {
                await _tokenService.RevokeToken(accessToken);
            }
        }

        public async Task SignUpAsync(UserSignUpRequest request)
        {
            var userRoleId = await GetRoleIdFromName(RoleName.User);
            var userRepo = _unitOfWork.Repository<User>();

            // Nếu cả Họ đệm và Tên đều để trống -> Tự động sinh tên mặc định theo giới tính
            if (string.IsNullOrWhiteSpace(request.FirstName) && string.IsNullOrWhiteSpace(request.LastName))
            {
                var (defaultLastName, defaultFirstName) = UserNameGeneratorUtil.GenerateDefaultName(request.Gender);
                request.LastName = defaultLastName;
                request.FirstName = defaultFirstName;
            }

            var username = await GenerateUserNameAsync(request.FirstName!, request.LastName!, request.UserName);

            var newUser = request.Adapt<User>();
            newUser.GuidId = Guid.NewGuid();
            newUser.UserName = username;
            newUser.PasswordHash = StringUtil.HashPassword(request.Password);
            newUser.RoleId = userRoleId;
            newUser.IsEmailActived = false;
            newUser.IsLocked = false;

            userRepo.Add(newUser);
            await _unitOfWork.SaveChangesAsync();

            _logger.LogInformation("User được tạo mới với ID = {ID}", newUser.Id);
        }

        public async Task ToggleLockUserAsync(Guid userId)
        {
            var userRepo = _unitOfWork.Repository<User>();
            var user = await userRepo.GetFirstAsync(u => u.GuidId == userId, includes: u => u.Role);
            if (user == null)
            {
                throw CustomException.NotFound("Người dùng không tồn tại.");
            }

            // Chặn khóa tài khoản Admin
            if (user.UserName == "admin" || user.Role?.RoleName == RoleName.Admin.ToString())
            {
                throw CustomException.NotFound("Không thể khóa tài khoản Admin hệ thống.");
            }

            user.IsLocked = !user.IsLocked;
            userRepo.Update(user);
            await _unitOfWork.SaveChangesAsync();
        }

        public async Task<bool> IsInRoleAsync(long userId, RoleName roleName)
        {
            var userRepo = _unitOfWork.Repository<User>();
            var roleId = await GetRoleIdFromName(roleName);
            var isInRole = await userRepo.ExistsAsync(u => u.Id == userId && u.RoleId == roleId);
            return isInRole;
        }

        #region Private Methods
        private Task<long> GetRoleIdFromName(RoleName name) => GetRoleIdFromName(name.ToString());

        private async Task<long> GetRoleIdFromName(string name)
        {
            var roleId = await _unitOfWork.Repository<Role>().GetFirstAsync(
                predicate: r => r.RoleName == name,
                selector: r => r.Id);

            if (roleId == 0)
                throw CustomException.BadRequest($"Vai trò '{name}' không tồn tại");

            return roleId;
        }

        private async Task<string> GenerateUserNameAsync(string firstName, string lastName, string? requestUserName)
        {
            if (!string.IsNullOrWhiteSpace(requestUserName))
            {
                return requestUserName.Trim();
            }

            var cleanFirstName = StringUtil.RemoveDiacritics(firstName);

            var lastNameWords = lastName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var lastNameInitials = new System.Text.StringBuilder();
            foreach (var word in lastNameWords)
            {
                var cleanWord = StringUtil.RemoveDiacritics(word);
                if (!string.IsNullOrWhiteSpace(cleanWord))
                {
                    lastNameInitials.Append(cleanWord[0]);
                }
            }

            var baseUserName = $"{cleanFirstName}{lastNameInitials}";
            if (string.IsNullOrWhiteSpace(baseUserName))
            {
                baseUserName = "user";
            }

            var userRepo = _unitOfWork.Repository<User>();

            if (!await userRepo.ExistsAsync(u => u.UserName == baseUserName))
            {
                return baseUserName;
            }

            int postfix = 2;
            while (true)
            {
                var candidate = $"{baseUserName}{postfix}";
                if (!await userRepo.ExistsAsync(u => u.UserName == candidate))
                {
                    return candidate;
                }
                postfix++;
            }
        }
        #endregion

        #region Override Methods

        protected override async Task BeforeCreateAsync<TCreateRequest>(User entity, TCreateRequest request)
        {
            // Nếu cả Họ đệm và Tên đều để trống -> Tự động sinh tên mặc định theo giới tính
            if (string.IsNullOrWhiteSpace(entity.FirstName) && string.IsNullOrWhiteSpace(entity.LastName))
            {
                var (defaultLastName, defaultFirstName) = UserNameGeneratorUtil.GenerateDefaultName(entity.Gender);
                entity.LastName = defaultLastName;
                entity.FirstName = defaultFirstName;
            }

            if (request is UserCreateRequest createReq)
            {
                // Không thể gán quyền admin
                if (string.Equals(createReq.RoleName, nameof(RoleName.Admin), StringComparison.OrdinalIgnoreCase))
                {
                    throw CustomException.BadRequest("Không thể tạo tài khoản mới với quyền admin");
                }

                // Mã hóa mật khẩu
                if (string.IsNullOrEmpty(createReq.Password))
                {
                    var pass = StringUtil.RandomPass(7);
                    var settings = await _settingService.GetAllSettingsAsync();
                    await _mailService.SendEmailAsync(
                        entity.Email, 
                        "Tài khoản mới", 
                        settings.GetValue<string>(IdentityConfigKeys.NEW_ACCOUNT_EMAIL_TEMPLATE_KEY), 
                        new Dictionary<string, string>
                        {
                            ["EMAIL"] = entity.Email,
                            ["MAT_KHAU"] = pass,
                        });
                    entity.PasswordHash = StringUtil.HashPassword(pass);
                }
                else
                {
                    entity.PasswordHash = StringUtil.HashPassword(createReq.Password);
                }    
                entity.RoleId = await GetRoleIdFromName(string.IsNullOrWhiteSpace(createReq.RoleName) ? nameof(RoleName.User) : createReq.RoleName);
            }

            await base.BeforeCreateAsync(entity, request);
        }

        protected override async Task BeforeUpdateAsync<TUpdateRequest>(User entity, TUpdateRequest request)
        {
            // Nếu cả Họ đệm và Tên đều để trống khi cập nhật -> Tự động sinh tên mặc định theo giới tính
            if (string.IsNullOrWhiteSpace(entity.FirstName) && string.IsNullOrWhiteSpace(entity.LastName))
            {
                var (defaultLastName, defaultFirstName) = UserNameGeneratorUtil.GenerateDefaultName(entity.Gender);
                entity.LastName = defaultLastName;
                entity.FirstName = defaultFirstName;
            }

            if (await IsInRoleAsync(entity.Id, RoleName.Admin))
            {
                throw CustomException.BadRequest("Không thể cập nhật thông tin của tài khoản Admin");
            }

            if (request is UserUpdateRequest updateReq)
            {
                // Không thể gán quyền admin
                if (string.Equals(updateReq.RoleName, nameof(RoleName.Admin), StringComparison.OrdinalIgnoreCase))
                {
                    throw CustomException.BadRequest("Không thể gán quyền Admin cho tài khoản");
                }

                entity.RoleId = await GetRoleIdFromName(string.IsNullOrWhiteSpace(updateReq.RoleName) ? nameof(RoleName.User) : updateReq.RoleName);

                if (updateReq.Avatar != null)
                {
                    var res = await _fileService.SaveFileAsync(updateReq.Avatar, false, false);

                    if (entity.AvatarImageId != null)
                    {
                        await _fileService.RemoveFileAsync(entity.AvatarImageId.Value);
                    }
                    entity.AvatarImageId = res.Id;
                    entity.AvatarUrl = res.SourcePath;
                }
            }

            await base.BeforeUpdateAsync(entity, request);
        }

        protected override async Task BeforeDeleteAsync(List<User> deletedEntities)
        {
            var adminRoleId = await GetRoleIdFromName(RoleName.Admin);
            if (deletedEntities.Any(u => u.RoleId == adminRoleId))
            {
                throw CustomException.BadRequest("Không thể xóa tài khoản Admin");
            }

            await base.BeforeDeleteAsync(deletedEntities);
        }

        #endregion
    }
}
