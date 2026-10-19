using Microsoft.AspNetCore.Identity;
namespace Slambook.Api.Modules.Identity;
public sealed class Creator : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";
}
