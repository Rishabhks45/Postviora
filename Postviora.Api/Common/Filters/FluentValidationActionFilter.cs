using FluentValidation;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Postviora.Api.Common.Filters;

public class FluentValidationActionFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument == null) continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (serviceProvider.GetService(validatorType) is IValidator validator)
            {
                var validationContext = new ValidationContext<object>(argument);
                var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);

                if (!result.IsValid)
                {
                    var errors = result.Errors
                        .GroupBy(e => e.PropertyName)
                        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

                    var apiResponse = ApiResponse<object>.Fail(
                        StatusCodes.Status400BadRequest,
                        "Validation failed for one or more fields.",
                        context.HttpContext.TraceIdentifier,
                        result.Errors.Select(e => e.ErrorMessage).ToList(),
                        errors);

                    context.Result = new BadRequestObjectResult(apiResponse);
                    return;
                }
            }
        }

        await next();
    }
}
