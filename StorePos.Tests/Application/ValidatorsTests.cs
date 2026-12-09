using FluentAssertions;
using StorePos.Application.Features.Auth.Commands.ChangePassword;
using StorePos.Application.Features.Auth.Commands.Login;
using StorePos.Application.Features.Auth.Commands.Register;
using StorePos.Application.Features.Auth.Commands.ResetPassword;
using StorePos.Application.Features.Users.Commands.CreateUser;
using StorePos.Application.Features.Users.Commands.SetUserRoles;
using Xunit;

namespace StorePos.Tests.Application;

public class ValidatorsTests
{
    [Fact]
    public void RegisterCommandValidator_AcceptsValid_AndRejectsInvalidInputs()
    {
        var validator = new RegisterCommandValidator();

        validator.Validate(new RegisterCommand("cashier_1", "cashier@storepos.local", "Cashier One", "Password@123"))
            .IsValid.Should().BeTrue();

        var invalid = validator.Validate(new RegisterCommand("ab", "not-an-email", "A", "short"));
        invalid.IsValid.Should().BeFalse();
        invalid.Errors.Select(e => e.PropertyName).Should().Contain(["Username", "Email", "FullName", "Password"]);

        validator.Validate(new RegisterCommand("bad user!", "a@b.com", "Valid Name", "Password@123"))
            .IsValid.Should().BeFalse();
    }

    [Fact]
    public void LoginCommandValidator_RequiresUsernameAndPassword()
    {
        var validator = new LoginCommandValidator();
        validator.Validate(new LoginCommand("admin", "secret", null)).IsValid.Should().BeTrue();
        validator.Validate(new LoginCommand("", "", null)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void ChangeAndResetPasswordValidators_EnforceMinLength()
    {
        var changeValidator = new ChangePasswordCommandValidator();
        changeValidator.Validate(new ChangePasswordCommand(Guid.NewGuid(), "old", "12345678")).IsValid.Should().BeTrue();
        changeValidator.Validate(new ChangePasswordCommand(Guid.NewGuid(), "", "123")).IsValid.Should().BeFalse();

        var resetValidator = new ResetPasswordCommandValidator();
        resetValidator.Validate(new ResetPasswordCommand("a@b.com", "tok", "12345678")).IsValid.Should().BeTrue();
        resetValidator.Validate(new ResetPasswordCommand("bad", "", "123")).IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateUserAndSetRolesValidators_ValidateFields()
    {
        var createValidator = new CreateUserCommandValidator();
        createValidator.Validate(new CreateUserCommand("user1", "u@storepos.local", "User One", "Password@123"))
            .IsValid.Should().BeTrue();
        createValidator.Validate(new CreateUserCommand("x", "bad", "Y", "123"))
            .IsValid.Should().BeFalse();

        var rolesValidator = new SetUserRolesCommandValidator();
        rolesValidator.Validate(new SetUserRolesCommand(Guid.NewGuid(), Guid.NewGuid(), ["Admin"])).IsValid.Should().BeTrue();
        rolesValidator.Validate(new SetUserRolesCommand(Guid.NewGuid(), Guid.NewGuid(), [])).IsValid.Should().BeFalse();
    }
}
