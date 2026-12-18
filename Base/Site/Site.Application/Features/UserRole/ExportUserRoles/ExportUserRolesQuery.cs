using MediatR;

namespace Site.Application.Features.UserRole.ExportUserRoles
{
    public class ExportUserRolesQuery : IRequest<string>
    {
        public string SiteId { get; set; }
    }
}
