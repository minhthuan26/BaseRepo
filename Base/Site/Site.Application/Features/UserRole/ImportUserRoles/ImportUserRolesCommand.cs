using MediatR;
using Site.Contract.DTOs;

namespace Site.Application.Features.UserRole.ImportUserRoles
{
    public class ImportUserRolesCommand : IRequest<List<UserRoleOutputDTO>>
    {
        public Stream Data { get; set; }
        public string FileName { get; set; }
        public string SiteId { get; set; }
    }
}
