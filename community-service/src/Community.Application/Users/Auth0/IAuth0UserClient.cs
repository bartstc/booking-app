using System.Threading.Tasks;

namespace Community.Application.Users.Auth0
{
    public interface IAuth0UserClient
    {
        Task<string> CreateUserAsync(string name, string email, string password);
    }
}
