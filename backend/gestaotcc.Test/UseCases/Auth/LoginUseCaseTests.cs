using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Auth;
using gestaotcc.Domain.Entities.User;
using NSubstitute;

namespace gestaotcc.Test.UseCases.Auth;

public class LoginUseCaseTests
{
    private readonly IUserGateway _userGateway = Substitute.For<IUserGateway>();
    private readonly IBcryptGateway _bcryptGateway = Substitute.For<IBcryptGateway>();
    private readonly ITokenGateway _tokenGateway = Substitute.For<ITokenGateway>();
    private readonly LoginUseCase _useCase;
    private readonly IAppLoggerGateway<LoginUseCase> _logger = Substitute.For<IAppLoggerGateway<LoginUseCase>>();

    public LoginUseCaseTests()
    {
        _useCase = new LoginUseCase(_userGateway, _bcryptGateway, _tokenGateway, _logger);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenUserNotFound()
    {
        // Arrange
        _userGateway.FindByEmail("notfound@example.com").Returns((UserEntity?)null);

        // Act
        var result = await _useCase.Execute("notfound@example.com", "any");

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenUserIsInactive()
    {
        var user = new UserEntity { Email = "user@example.com", Status = "INACTIVE" };
        _userGateway.FindByEmail(user.Email).Returns(user);

        var result = await _useCase.Execute(user.Email, "password");

        Assert.True(result.IsFailure);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenPasswordInvalid_ForActiveUser()
    {
        var user = new UserEntity { Email = "user@example.com", Status = "ACTIVE" };
        _userGateway.FindByEmail(user.Email).Returns(user);
        _bcryptGateway.VerifyHashPassword(user, "wrongpassword").Returns(false);

        var result = await _useCase.Execute(user.Email, "wrongpassword");

        Assert.True(result.IsFailure);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenUserIsInFirstAccessWithoutPlaintextFallback()
    {
        var user = new UserEntity { Email = "user@example.com", Status = "FIRST_ACCESS", Password = "plain-password" };
        _userGateway.FindByEmail(user.Email).Returns(user);

        var result = await _useCase.Execute(user.Email, "plain-password");

        Assert.True(result.IsFailure);
        Assert.Equal(409, result.ErrorDetails?.Status);
        _bcryptGateway.DidNotReceive().VerifyHashPassword(Arg.Any<UserEntity>(), Arg.Any<string>());
        _tokenGateway.DidNotReceive().CreateAccessToken(Arg.Any<UserEntity>());
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenHashVerificationRejectsAnArgument()
    {
        var user = new UserEntity { Email = "user@example.com", Status = "ACTIVE", Password = "not-a-bcrypt-hash" };
        _userGateway.FindByEmail(user.Email).Returns(user);
        _bcryptGateway.VerifyHashPassword(user, "anypass").Returns(_ => throw new ArgumentException("Invalid hash"));

        var result = await _useCase.Execute(user.Email, "anypass");

        Assert.True(result.IsFailure);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldPropagateUnexpectedHashVerificationFailure()
    {
        var user = new UserEntity { Email = "user@example.com", Status = "ACTIVE" };
        _userGateway.FindByEmail(user.Email).Returns(user);
        var failure = new InvalidOperationException("Falha inesperada na verificação");
        _bcryptGateway.VerifyHashPassword(user, "anypass").Returns(_ => throw failure);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => _useCase.Execute(user.Email, "anypass")));
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenTokenIsNull()
    {
        var user = new UserEntity { Email = "user@example.com", Status = "ACTIVE" };
        _userGateway.FindByEmail(user.Email).Returns(user);
        _bcryptGateway.VerifyHashPassword(user, "correctpass").Returns(true);
        _tokenGateway.CreateAccessToken(user).Returns((string?)null);

        var result = await _useCase.Execute(user.Email, "correctpass");

        Assert.True(result.IsFailure);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnSuccessWithoutLegacyDevPasswordFlags_WhenLoginIsValid_ForActiveUser()
    {
        var user = new UserEntity { Email = "dev-test@gmail.com", Status = "ACTIVE", Password = "Senha@123" };
        _userGateway.FindByEmail(user.Email).Returns(user);
        _bcryptGateway.VerifyHashPassword(user, "correctpass").Returns(true);
        _tokenGateway.CreateAccessToken(user).Returns("valid-token");

        var result = await _useCase.Execute(user.Email, "correctpass");

        Assert.True(result.IsSuccess);
        Assert.Equal("valid-token", result.Data.AccessToken);
        Assert.False(result.Data.IsDevTest);
        Assert.False(result.Data.IsTempDevTestPassword);
    }
}
