using ChowkBeram.Template.API.Contracts;
using ChowkBeram.Template.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChowkBeram.Template.API.Controllers;

[ApiController]
[Route("api/v1/items")]
public sealed class ItemsController(IItemService items) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "Items.Read")]
    [ProducesResponseType<ItemResponse>(200)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<ActionResult<ItemResponse>> Get(Guid id, CancellationToken ct)
    {
        var item = await items.FindAsync(id, ct);
        return item is null ? NotFound() : Ok(ItemResponse.From(item));
    }

    [HttpPost]
    [Authorize(Policy = "Items.Write")]
    [ProducesResponseType<ItemResponse>(201)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    public async Task<ActionResult<ItemResponse>> Create(CreateItem request, CancellationToken ct)
    {
        var result = await items.CreateAsync(new(request.Name), ct);
        if (!result.IsSuccess)
        {
            ModelState.AddModelError("name", result.Error.Message);
            return ValidationProblem(ModelState);
        }

        var response = ItemResponse.From(result.Value!);
        return CreatedAtAction(nameof(Get), new { id = response.Id }, response);
    }
}
