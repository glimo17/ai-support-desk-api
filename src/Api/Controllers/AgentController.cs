using Api.Data;
using Api.DTOs;
using Api.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/agent")]
public class AgentController : ControllerBase
{
    private readonly SupportDeskDbContext _context;
    private readonly IValidator<AgentTurnRequest> _validator;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AgentController> _logger;

    public AgentController(
        SupportDeskDbContext context,
        IValidator<AgentTurnRequest> validator,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AgentController> logger)
    {
        _context = context;
        _validator = validator;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("turns")]
    public async Task<ActionResult<AgentTurnResponse>> CreateTurn([FromBody] AgentTurnRequest request)
    {
        var validationResult = await _validator.ValidateAsync(request);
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

        // Verify user exists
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

        try
        {
            // Call the Python agent service
            var agentBaseUrl = Environment.GetEnvironmentVariable("AGENT_BASE_URL")
                ?? _configuration["AgentService:BaseUrl"]
                ?? "http://localhost:8000";

            var httpClient = _httpClientFactory.CreateClient();
            var timeoutSeconds = int.TryParse(
                Environment.GetEnvironmentVariable("AGENT_REQUEST_TIMEOUT_SECONDS"),
                out var configuredTimeout)
                ? Math.Clamp(configuredTimeout, 30, 600)
                : 300;
            httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            var requestPayload = new
            {
                message = request.Message,
                conversation_id = request.ConversationId.ToString(),
                user_id = request.UserId.ToString()
            };

            var json = JsonSerializer.Serialize(requestPayload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync($"{agentBaseUrl}/api/v1/agent/turns", content);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Agent service returned {StatusCode}", response.StatusCode);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new ErrorResponse(
                    TraceId: HttpContext.TraceIdentifier,
                    Error: new ErrorDetails(
                        Code: "AGENT_UNAVAILABLE",
                        Message: "Agent service is unavailable",
                        Details: $"Status code: {response.StatusCode}"
                    )
                ));
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            var agentResponse = JsonSerializer.Deserialize<JsonElement>(responseJson);

            var toolsInvoked = new List<ToolInvocation>();

            if (agentResponse.TryGetProperty("tool_invocations", out var toolsArray))
            {
                foreach (var tool in toolsArray.EnumerateArray())
                {
                    var toolName = tool.GetProperty("tool_name").GetString() ?? "";
                    var arguments = tool.GetProperty("arguments").GetString() ?? "";
                    var resultSummary = tool.GetProperty("result_summary").GetString() ?? "";

                    toolsInvoked.Add(new ToolInvocation(
                        ToolName: toolName,
                        Arguments: arguments,
                        ResultSummary: resultSummary
                    ));

                    // Store tool invocation in database
                    var agentLog = new AgentLog
                    {
                        Id = Guid.NewGuid(),
                        ConversationId = request.ConversationId,
                        ToolName = toolName,
                        Arguments = arguments,
                        Result = resultSummary,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.AgentLogs.Add(agentLog);
                }

                await _context.SaveChangesAsync();
            }

            var reply = agentResponse.GetProperty("reply").GetString() ?? "";

            _logger.LogInformation(
                "Agent turn completed for conversation {ConversationId}, invoked {ToolCount} tools",
                request.ConversationId,
                toolsInvoked.Count
            );

            return Ok(new AgentTurnResponse(
                ConversationId: request.ConversationId,
                Reply: reply,
                ToolInvocations: toolsInvoked,
                CreatedAt: DateTime.UtcNow
            ));
        }
        catch (TaskCanceledException ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError(ex, "Agent request timed out");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "AGENT_UNAVAILABLE",
                    Message: "The agent did not respond before the configured timeout"
                )
            ));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to connect to agent service");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "AGENT_UNAVAILABLE",
                    Message: "Failed to connect to agent service",
                    Details: ex.Message
                )
            ));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing agent turn");
            return StatusCode(StatusCodes.Status500InternalServerError, new ErrorResponse(
                TraceId: HttpContext.TraceIdentifier,
                Error: new ErrorDetails(
                    Code: "TOOL_EXECUTION_FAILED",
                    Message: "An error occurred while processing the agent turn",
                    Details: ex.Message
                )
            ));
        }
    }

    [HttpGet("logs/{conversationId}")]
    public async Task<ActionResult<AgentLogListResponse>> GetLogs(Guid conversationId)
    {
        var logs = await _context.AgentLogs
            .Where(l => l.ConversationId == conversationId)
            .OrderBy(l => l.CreatedAt)
            .Select(l => new AgentLogResponse
            (
                l.Id,
                l.ConversationId,
                l.ToolName,
                l.Arguments,
                l.Result,
                l.CreatedAt
            ))
            .ToListAsync();

        return Ok(new AgentLogListResponse(
            Logs: logs,
            Total: logs.Count
        ));
    }
}
