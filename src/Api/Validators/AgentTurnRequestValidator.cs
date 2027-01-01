using Api.DTOs;
using FluentValidation;

namespace Api.Validators;

public class AgentTurnRequestValidator : AbstractValidator<AgentTurnRequest>
{
    public AgentTurnRequestValidator()
    {
        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Message is required")
            .Length(1, 2000).WithMessage("Message must be between 1 and 2000 characters");

        RuleFor(x => x.ConversationId)
            .NotEmpty().WithMessage("ConversationId is required");

        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("UserId is required");
    }
}
