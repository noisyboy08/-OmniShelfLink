namespace OmniShelfLink.Application.DTOs;

public record DispatchRequestDto(
    int     BatchId,
    decimal MinimumWeightKg,
    decimal MinimumValueINR,
    string? VehicleNumber,
    string? DriverName
);
