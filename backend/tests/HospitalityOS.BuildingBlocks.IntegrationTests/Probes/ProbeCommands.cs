using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.BuildingBlocks.IntegrationTests.Probes;

public sealed record ChargeRegistered(Guid ChargeId, decimal Amount);

/// <summary>An idempotent command like "post charge": creates a row and returns a server-generated id.</summary>
public sealed record RegisterProbeCharge(Guid Reference, decimal Amount) : ICommand<Result<ChargeRegistered>>, IIdempotentCommand;

/// <summary>Same as <see cref="RegisterProbeCharge"/>, but waits at <see cref="ProbeGate"/> before finishing.</summary>
public sealed record RegisterSlowProbeCharge(Guid Reference, decimal Amount) : ICommand<Result<ChargeRegistered>>, IIdempotentCommand;

/// <summary>Writes a row, then fails: nothing may be stored, neither the row nor the idempotency record.</summary>
public sealed record RegisterFailingProbeCharge(Guid Reference, decimal Amount) : ICommand<Result<ChargeRegistered>>, IIdempotentCommand;

public sealed record CreateProbeRoom(Guid Id, string Number, string Secret, bool FailAfterSave = false) : ICommand<Result>;

public sealed record RenameProbeRoom(Guid Id, string Number) : ICommand<Result>;

public sealed record ChangeProbeRoomSecret(Guid Id, string Secret) : ICommand<Result>;

public sealed record DeleteProbeRoom(Guid Id) : ICommand<Result>;

/// <summary>Counts handler executions and lets a test hold a handler mid-flight.</summary>
public sealed class ProbeGate
{
    private int _executions;

    public int Executions => _executions;

    public TaskCompletionSource Entered { get; private set; } = NewSource();

    public TaskCompletionSource Release { get; private set; } = NewSource();

    public void Reset()
    {
        Entered = NewSource();
        Release = NewSource();
    }

    public void Record() => Interlocked.Increment(ref _executions);

    private static TaskCompletionSource NewSource() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

internal sealed class RegisterProbeChargeHandler(ProbeDbContext db, ITenantContext tenant, ProbeGate gate)
    : ICommandHandler<RegisterProbeCharge, Result<ChargeRegistered>>
{
    public Task<Result<ChargeRegistered>> HandleAsync(RegisterProbeCharge request, CancellationToken cancellationToken) =>
        ProbeCharges.RegisterAsync(db, tenant, gate, request.Reference, request.Amount, cancellationToken);
}

internal sealed class RegisterSlowProbeChargeHandler(ProbeDbContext db, ITenantContext tenant, ProbeGate gate)
    : ICommandHandler<RegisterSlowProbeCharge, Result<ChargeRegistered>>
{
    public async Task<Result<ChargeRegistered>> HandleAsync(RegisterSlowProbeCharge request, CancellationToken cancellationToken)
    {
        var result = await ProbeCharges.RegisterAsync(db, tenant, gate, request.Reference, request.Amount, cancellationToken);
        gate.Entered.TrySetResult();
        await gate.Release.Task.WaitAsync(cancellationToken);
        return result;
    }
}

internal sealed class RegisterFailingProbeChargeHandler(ProbeDbContext db, ITenantContext tenant, ProbeGate gate)
    : ICommandHandler<RegisterFailingProbeCharge, Result<ChargeRegistered>>
{
    public async Task<Result<ChargeRegistered>> HandleAsync(RegisterFailingProbeCharge request, CancellationToken cancellationToken)
    {
        await ProbeCharges.RegisterAsync(db, tenant, gate, request.Reference, request.Amount, cancellationToken);
        return Error.BusinessRule("testing.charge_rejected", "The probe charge was rejected.");
    }
}

internal sealed class CreateProbeRoomHandler(ProbeDbContext db, ITenantContext tenant) : ICommandHandler<CreateProbeRoom, Result>
{
    public async Task<Result> HandleAsync(CreateProbeRoom request, CancellationToken cancellationToken)
    {
        db.Rooms.Add(new ProbeRoom { Id = request.Id, TenantId = tenant.RequireTenantId(), Number = request.Number, Secret = request.Secret });
        await db.SaveChangesAsync(cancellationToken);
        return request.FailAfterSave ? Error.BusinessRule("testing.room_rejected", "The probe room was rejected.") : Result.Success();
    }
}

internal sealed class RenameProbeRoomHandler(ProbeDbContext db) : ICommandHandler<RenameProbeRoom, Result>
{
    public async Task<Result> HandleAsync(RenameProbeRoom request, CancellationToken cancellationToken)
    {
        var room = await db.Rooms.SingleAsync(candidate => candidate.Id == request.Id, cancellationToken);
        room.Number = request.Number;
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class ChangeProbeRoomSecretHandler(ProbeDbContext db) : ICommandHandler<ChangeProbeRoomSecret, Result>
{
    public async Task<Result> HandleAsync(ChangeProbeRoomSecret request, CancellationToken cancellationToken)
    {
        var room = await db.Rooms.SingleAsync(candidate => candidate.Id == request.Id, cancellationToken);
        room.Secret = request.Secret;
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class DeleteProbeRoomHandler(ProbeDbContext db) : ICommandHandler<DeleteProbeRoom, Result>
{
    public async Task<Result> HandleAsync(DeleteProbeRoom request, CancellationToken cancellationToken)
    {
        db.Rooms.Remove(await db.Rooms.SingleAsync(candidate => candidate.Id == request.Id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class ProbeCharges
{
    public static async Task<Result<ChargeRegistered>> RegisterAsync(
        ProbeDbContext db,
        ITenantContext tenant,
        ProbeGate gate,
        Guid reference,
        decimal amount,
        CancellationToken cancellationToken)
    {
        gate.Record();
        var charge = new ProbeCharge { Id = Guid.CreateVersion7(), TenantId = tenant.RequireTenantId(), Reference = reference, Amount = amount };
        db.Charges.Add(charge);
        await db.SaveChangesAsync(cancellationToken);
        return new ChargeRegistered(charge.Id, amount);
    }
}
