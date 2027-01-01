using Api.Data;
using Api.DTOs;
using Api.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/tickets")]
public class TicketsController : ControllerBase
{
    private readonly SupportDeskDbContext _context;
    private readonly IValidator<CreateTicketRequest> _createValidator;
    private readonly IValidator<UpdateTicketStatusRequest> _updateValidator;
    private readonly ILogger<TicketsController> _logger;

    public TicketsController(
        SupportDeskDbContext context,
        IValidator<CreateTicketRequest> createValidator,
        IValidator<UpdateTicketStatusRequest> updateValidator,
        ILogger<TicketsController> logger)
    {
        _context = context;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<TicketResponse>> CreateTicket([FromBody] CreateTicketRequest request)
    {
        var validationResult = await _createValidator.ValidateAsync(request);
        if (!validationResult.IsValid)
        {
            var errors = string.Join("; ", validationResult.Errors.Select(e => e.ErrorMessage));
            return BadRequest(new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "VALIDATION_ERROR",
                    Message: "Validation failed",
                    Details: errors
                )
            ));
        }

        // Check if user exists
        var userExists = await _context.Users.AnyAsync(u => u.Id == request.UserId);
        if (!userExists)
        {
            return NotFound(new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "NOT_FOUND",
                    Message: $"User with ID {request.UserId} not found"
                )
            ));
        }

        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            Id = Guid.NewGuid(),
            Title = request.Title,
            Description = request.Description,
            Status = request.Status,
            Priority = request.Priority,
            UserId = request.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.Tickets.Add(ticket);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created ticket {TicketId} for user {UserId}", ticket.Id, ticket.UserId);

        var response = new TicketResponse(
            Id: ticket.Id,
            Title: ticket.Title,
            Description: ticket.Description,
            Status: ticket.Status,
            Priority: ticket.Priority,
            UserId: ticket.UserId,
            CreatedAt: ticket.CreatedAt,
            UpdatedAt: ticket.UpdatedAt
        );

        return CreatedAtAction(nameof(GetTicket), new { id = ticket.Id }, response);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TicketResponse>> GetTicket(Guid id)
    {
        var ticket = await _context.Tickets.FindAsync(id);

        if (ticket == null)
        {
            return NotFound(new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "NOT_FOUND",
                    Message: $"Ticket with ID {id} not found"
                )
            ));
        }

        var response = new TicketResponse(
            Id: ticket.Id,
            Title: ticket.Title,
            Description: ticket.Description,
            Status: ticket.Status,
            Priority: ticket.Priority,
            UserId: ticket.UserId,
            CreatedAt: ticket.CreatedAt,
            UpdatedAt: ticket.UpdatedAt
        );

        return Ok(response);
    }

    [HttpGet]
    public async Task<ActionResult<TicketListResponse>> GetTickets(
        [FromQuery] string? status = null,
        [FromQuery] string? priority = null,
        [FromQuery] Guid? userId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _context.Tickets.AsQueryable();

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(t => t.Status == status);
        }

        if (!string.IsNullOrEmpty(priority))
        {
            query = query.Where(t => t.Priority == priority);
        }

        if (userId.HasValue)
        {
            query = query.Where(t => t.UserId == userId.Value);
        }

        var total = await query.CountAsync();

        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TicketResponse
            (
                t.Id,
                t.Title,
                t.Description,
                t.Status,
                t.Priority,
                t.UserId,
                t.CreatedAt,
                t.UpdatedAt
            ))
            .ToListAsync();

        return Ok(new TicketListResponse(
            Tickets: tickets,
            Total: total,
            Page: page,
            PageSize: pageSize
        ));
    }

    [HttpPatch("{id}/status")]
    public async Task<ActionResult<TicketResponse>> UpdateTicketStatus(
        Guid id,
        [FromBody] UpdateTicketStatusRequest request)
    {
        var validationResult = await _updateValidator.ValidateAsync(request);
        if (!validationResult.IsValid)
        {
            var errors = string.Join("; ", validationResult.Errors.Select(e => e.ErrorMessage));
            return BadRequest(new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "VALIDATION_ERROR",
                    Message: "Validation failed",
                    Details: errors
                )
            ));
        }

        var ticket = await _context.Tickets.FindAsync(id);

        if (ticket == null)
        {
            return NotFound(new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "NOT_FOUND",
                    Message: $"Ticket with ID {id} not found"
                )
            ));
        }

        ticket.Status = request.Status;
        ticket.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation("Updated ticket {TicketId} status to {Status}", ticket.Id, ticket.Status);

        var response = new TicketResponse(
            Id: ticket.Id,
            Title: ticket.Title,
            Description: ticket.Description,
            Status: ticket.Status,
            Priority: ticket.Priority,
            UserId: ticket.UserId,
            CreatedAt: ticket.CreatedAt,
            UpdatedAt: ticket.UpdatedAt
        );

        return Ok(response);
    }
}
