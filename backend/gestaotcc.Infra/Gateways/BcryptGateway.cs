using BCrypt.Net;
using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Entities.User;
using static BCrypt.Net.BCrypt;

namespace gestaotcc.Infra.Gateways;
public class BcryptGateway : IBcryptGateway
{
    private const int WorkFactor = 12;
    public string GenerateHashPassword(string password)
    {
        var hashedPassword = HashPassword(password, WorkFactor);
        return hashedPassword;
    }

    public bool VerifyHashPassword(UserEntity user, string password)
    {
        if (string.IsNullOrWhiteSpace(user?.Password) || string.IsNullOrEmpty(password))
            return false;

        try
        {
            return Verify(password, user.Password);
        }
        catch (Exception ex) when (ex is SaltParseException or ArgumentException)
        {
            return false;
        }
    }
}
