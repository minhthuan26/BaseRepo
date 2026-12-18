using MediatR;
using Site.Contract.DTOs;

namespace Site.Application.Features.UserRole.GetRolesByUser
{
    public class GetRolesByUserQuery : IRequest<List<RoleOutputDTO>>
    {
        public string UserId { get; set; }
        public string SiteId { get; set; }
    }
}
