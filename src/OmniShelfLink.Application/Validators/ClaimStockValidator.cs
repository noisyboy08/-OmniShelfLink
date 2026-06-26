using FluentValidation;
using OmniShelfLink.Application.Commands;
using OmniShelfLink.Application.DTOs;

namespace OmniShelfLink.Application.Validators;

public class ClaimStockValidator : AbstractValidator<ClaimStockCommand>
{
    public ClaimStockValidator()
    {
        RuleFor(x => x.StoreId).GreaterThan(0);
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be at least 1.")
            .LessThanOrEqualTo(500).WithMessage("Single order cannot exceed 500 units.");
    }
}
