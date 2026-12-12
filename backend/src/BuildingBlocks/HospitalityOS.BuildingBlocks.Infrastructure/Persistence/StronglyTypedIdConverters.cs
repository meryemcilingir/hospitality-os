using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>Stores <see cref="TenantId"/> as <c>uuid</c>.</summary>
public sealed class TenantIdConverter() : ValueConverter<TenantId, Guid>(id => id.Value, value => new TenantId(value));

/// <summary>Stores <see cref="PropertyId"/> as <c>uuid</c>.</summary>
public sealed class PropertyIdConverter() : ValueConverter<PropertyId, Guid>(id => id.Value, value => new PropertyId(value));
