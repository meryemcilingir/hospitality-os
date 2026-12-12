using FluentValidation;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;

// The namespace imitates a module so the Module log/span value can be checked.
namespace HospitalityOS.Modules.Testing.Features;

/// <summary>Records which pipeline steps ran, in order.</summary>
public sealed class CallLog
{
    public List<string> Entries { get; } = [];
}

public sealed record CreateBooking(string GuestName, int Nights) : ICommand<Result<Guid>>;

internal sealed class CreateBookingValidator : AbstractValidator<CreateBooking>
{
    public CreateBookingValidator()
    {
        RuleFor(command => command.GuestName).NotEmpty();
        RuleFor(command => command.Nights).GreaterThan(0).LessThanOrEqualTo(30);
    }
}

internal sealed class CreateBookingHandler(CallLog log) : ICommandHandler<CreateBooking, Result<Guid>>
{
    public static readonly Guid CreatedId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    public Task<Result<Guid>> HandleAsync(CreateBooking request, CancellationToken cancellationToken)
    {
        log.Entries.Add("handler");
        Result<Guid> result = request.Nights == 13
            ? Error.BusinessRule("testing.unlucky_stay", "No 13-night stays.")
            : CreatedId;
        return Task.FromResult(result);
    }
}

public sealed record CancelBooking(Guid BookingId) : ICommand<Result>;

internal sealed class CancelBookingHandler : ICommandHandler<CancelBooking, Result>
{
    public Task<Result> HandleAsync(CancelBooking request, CancellationToken cancellationToken) =>
        Task.FromResult(request.BookingId == Guid.Empty
            ? Result.Failure(Error.NotFound("testing.booking_not_found", "Booking not found."))
            : Result.Success());
}

public sealed record UpdateGuestAddress(Address Address) : ICommand<Result>;

public sealed record Address(string Street, string PostalCode);

internal sealed class UpdateGuestAddressValidator : AbstractValidator<UpdateGuestAddress>
{
    public UpdateGuestAddressValidator()
    {
        RuleFor(command => command.Address.PostalCode).NotEmpty();
        RuleFor(command => command.Address.Street).NotEmpty().WithMessage("Street is required.");
    }
}

/// <summary>Second validator for the same command: all validators run and their failures are merged.</summary>
internal sealed class UpdateGuestAddressStreetLengthValidator : AbstractValidator<UpdateGuestAddress>
{
    public UpdateGuestAddressStreetLengthValidator() =>
        RuleFor(command => command.Address.Street).MinimumLength(3).WithMessage("Street is too short.");
}

internal sealed class UpdateGuestAddressHandler : ICommandHandler<UpdateGuestAddress, Result>
{
    public Task<Result> HandleAsync(UpdateGuestAddress request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());
}

public sealed record GetBookingCount : IQuery<Result<int>>;

internal sealed class GetBookingCountHandler(CallLog log) : IQueryHandler<GetBookingCount, Result<int>>
{
    public Task<Result<int>> HandleAsync(GetBookingCount request, CancellationToken cancellationToken)
    {
        log.Entries.Add("handler");
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Result<int>>(42);
    }
}

public sealed record ExplodingCommand : ICommand<Result>;

internal sealed class ExplodingCommandHandler : ICommandHandler<ExplodingCommand, Result>
{
    public Task<Result> HandleAsync(ExplodingCommand request, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Infrastructure failure.");
}

/// <summary>A command nobody handles.</summary>
public sealed record OrphanCommand : ICommand<Result>;

/// <summary>Behaviour that only applies to commands (like the future transaction behaviour).</summary>
internal sealed class CommandOnlyBehavior<TRequest, TResult>(CallLog log) : IPipelineBehavior<TRequest, TResult>
    where TRequest : ICommand<TResult>
    where TResult : Result
{
    public Task<TResult> HandleAsync(TRequest request, Func<CancellationToken, Task<TResult>> continuation, CancellationToken cancellationToken)
    {
        log.Entries.Add("command-only");
        return continuation(cancellationToken);
    }
}
