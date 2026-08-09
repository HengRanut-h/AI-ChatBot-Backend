using AiChatbot.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace AiChatbot.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult<ApiResponse<T>> Success<T>(T data, string message = "Request completed successfully.")
        => Ok(ApiResponse<T>.Ok(data, message, HttpContext.TraceIdentifier));

    protected ActionResult<ApiResponse<T>> CreatedSuccess<T>(T data, string message = "Resource created successfully.")
        => StatusCode(StatusCodes.Status201Created, ApiResponse<T>.Ok(data, message, HttpContext.TraceIdentifier));
}
