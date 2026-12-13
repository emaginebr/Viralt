using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Viralt.Domain.Services;
using Viralt.DTO.Domain;

namespace Viralt.API.Auth;

/// <summary>
/// Routes that receive card or CPF/CNPJ data (feature 017, skill <c>pagamento-asaas</c>): a model binding
/// error answers 400 "Dados inválidos. Confira os campos e tente de novo." <b>without</b> the
/// <c>ModelState</c> errors, which may echo what was typed. Runs before the automatic 400 of
/// <c>[ApiController]</c> (order −3000 &lt; −2000).
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class SensitivePayloadAttribute : Attribute, IActionFilter, IOrderedFilter
{
    public int Order => -3000;

    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ModelState.IsValid)
            return;
        context.Result = new BadRequestObjectResult(new StatusResult
        {
            Sucesso = false,
            Mensagem = BillingMessages.INVALID_DATA,
            Erros = Array.Empty<string>()
        })
        { StatusCode = StatusCodes.Status400BadRequest };
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
