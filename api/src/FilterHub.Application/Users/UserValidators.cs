using FluentValidation;

namespace FilterHub.Application.Users;

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleFor(x => x.Password).NotEmpty().StrongPassword();
        RuleFor(x => x.Role).IsInEnum();
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).When(x => x.Name is not null);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.Password).StrongPassword().When(x => x.Password is not null);
        RuleFor(x => x)
            .Must(x => x.Name is not null || x.Role is not null || x.Password is not null || x.Unlock is not null)
            .WithName("request")
            .WithMessage("Provide at least one field to change.");
    }
}
