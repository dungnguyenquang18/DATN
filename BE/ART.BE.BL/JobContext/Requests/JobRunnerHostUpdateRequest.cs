using ART.BE.BL.JobContext.Entities;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;

namespace ART.BE.BL.JobContext.Requests
{
    public class JobRunnerHostUpdateRequest : UpdateRequest<JobRunnerHost>
    {
        [AppDisplayName("Tên host")]
        [AppLength(1, 200)]
        [AppRequired]
        public string? Name { get; set; }
    }
}
