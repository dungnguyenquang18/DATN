using ART.BE.BL.Base;
using ART.BE.Shared.Base;
using ART.BE.Shared.Requests;
using Mapster;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Base
{
    /// <summary>
    /// Controller cơ sở cho các API, cung cấp các phương thức và thuộc tính chung cho các controller kế thừa.
    /// </summary>
    [ApiController]
    public abstract class BaseApiController : ControllerBase
    {
        protected readonly ILogger _logger;

        public BaseApiController(ILoggerFactory loggerFactory)
        {
            _logger = loggerFactory.CreateLogger(GetType());
        }
    }

    /// <summary>
    /// Controller cơ sở cho các API CRUD, cung cấp các phương thức và thuộc tính chung cho các controller kế thừa.
    /// </summary>
    /// <typeparam name="TEntity">Đối tượng thao tác</typeparam>
    /// <typeparam name="TDto">Đối tượng dữ liệu truyền về client</typeparam>
    [ApiController]
    public abstract class BaseCRUDController<TEntity, TDto, TPagingRequest, TCreateRequest, TUpdateRequest> : BaseApiController
        where TEntity : BaseEntity
        where TPagingRequest : PagingRequest<TEntity>
        where TCreateRequest : CreateRequest<TEntity>
        where TUpdateRequest : UpdateRequest<TEntity>
    {
        protected readonly ICRUDService<TEntity> _service;

        public BaseCRUDController(
            ILoggerFactory loggerFactory,
            ICRUDService<TEntity> service) : base(loggerFactory)
        {
            _service = service;
        }

        [HttpPost("paging")]
        public virtual async Task<IActionResult> GetPaging([FromBody] TPagingRequest request)
        {
            var res = await _service.GetPagingAsync<TPagingRequest, TDto>(request);
            return Ok(res);
        }

        [HttpGet]
        public virtual async Task<IActionResult> GetAll()
        {
            var res = await _service.GetAsync<TDto>();
            return Ok(res);
        }

        [HttpGet("{id:guid}")]
        public virtual async Task<IActionResult> GetById(Guid id)
        {
            var res = await _service.GetByIdAsync<TDto>(id);
            return Ok(res);
        }

        [HttpPost]
        public virtual async Task<IActionResult> Create([FromBody] TCreateRequest request)
        {
            var entity = await _service.CreateAsync(request);
            var res = entity.Adapt<TDto>();
            return Ok(res);
        }

        [HttpPut]
        public virtual async Task<IActionResult> Update([FromBody] TUpdateRequest request)
        {
            var entity = await _service.UpdateAsync(request);
            var res = entity.Adapt<TDto>();
            return Ok(res);
        }

        [HttpDelete]
        public virtual async Task<IActionResult> Delete([FromBody] DeleteRequest request)
        {
            await _service.DeleteAsync(request);
            return Ok();
        }
    }
}
