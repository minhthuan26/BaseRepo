using MediatR;

namespace Gateway.Application.Features.User.ExportUsers
{
    public class ExportUsersQuery : IRequest<string>
    {
        public string SiteId { get; set; }
    }
}
