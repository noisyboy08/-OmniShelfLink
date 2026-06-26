using FluentValidation;

namespace OmniShelfLink.Application.Validators;

public class DispatchRequestValidator : AbstractValidator<DispatchRequestDto>
{
    public DispatchRequestValidator()
    {
        RuleFor(x => x.BatchId)
            .GreaterThan(0).WithMessage("BatchId must be a positive integer.");

        RuleFor(x => x.MinimumWeightKg)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Minimum weight cannot be negative.");

        RuleFor(x => x.MinimumValueINR)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Minimum value cannot be negative.");

        // At least one threshold must be set
        RuleFor(x => x)
            .Must(x => x.MinimumWeightKg > 0 || x.MinimumValueINR > 0)
            .WithMessage("At least one dispatch threshold (weight or value) must be greater than zero.");

        RuleFor(x => x.VehicleNumber)
            .MaximumLength(20).When(x => x.VehicleNumber is not null)
            .WithMessage("Vehicle number cannot exceed 20 characters.");
    }
}
