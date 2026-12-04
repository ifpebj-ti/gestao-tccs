using gestaotcc.Application.UseCases.Semester;
using gestaotcc.Domain.Dtos.Semester;
using gestaotcc.Domain.Errors;
using gestaotcc.WebApi.Validators;
using gestaotcc.WebApi.Validators.Semester;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace gestaotcc.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class SemesterController : ControllerBase
{
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR, LIBRARY, BANKING")]
    [HttpGet("all")]
    public async Task<ActionResult<List<SemesterDTO>>> FindAll([FromServices] FindAllSemestersUseCase findAllUseCase)
    {
        var result = await findAllUseCase.Execute();
        return Ok(result.Data);
    }

    [Authorize] // Qualquer usuário logado pode precisar saber os semestres ativos para filtrar
    [HttpGet("active")]
    public async Task<ActionResult<List<SemesterDTO>>> FindActive([FromServices] FindActiveSemestersUseCase findActiveUseCase)
    {
        var result = await findActiveUseCase.Execute();
        return Ok(result.Data);
    }

    [Authorize(Roles = "ADMIN, COORDINATOR")]
    [HttpPost]
    public async Task<ActionResult> Create(
        [FromServices] CreateSemesterUseCase createUseCase,
        [FromBody] CreateSemesterDTO dto)
    {
        await ValidateSemesterAsync(dto);

        var result = await createUseCase.Execute(dto);
        if (!result.IsSuccess) return MapFailureResult(result);
        return Ok(result.Data);
    }

    [Authorize(Roles = "ADMIN, COORDINATOR")]
    [HttpPut("{id}")]
    public async Task<ActionResult> Update(
        [FromServices] UpdateSemesterUseCase updateUseCase,
        [FromRoute] long id,
        [FromBody] CreateSemesterDTO dto)
    {
        await ValidateSemesterAsync(dto);

        var result = await updateUseCase.Execute(id, dto);
        if (!result.IsSuccess) return MapFailureResult(result);
        return Ok(result.Data);
    }

    private static async Task ValidateSemesterAsync(CreateSemesterDTO dto)
    {
        var validator = new CreateSemesterValidator();
        var validationResult = await validator.ValidateAsync(dto);
        if (!validationResult.IsValid)
        {
            throw new ValidatorException(validationResult.ToString());
        }
    }

    private ActionResult MapFailureResult<T>(ResultPattern<T> result) =>
        result.ErrorDetails?.Status switch
        {
            404 => NotFound(result.ErrorDetails),
            409 => Conflict(result.ErrorDetails),
            _ => BadRequest(result.Message)
        };

    [Authorize(Roles = "ADMIN")]
    [HttpDelete("{id}")]
    public async Task<ActionResult> Delete(
        [FromServices] DeleteSemesterUseCase deleteUseCase,
        [FromRoute] long id)
    {
        var result = await deleteUseCase.Execute(id);
        if (!result.IsSuccess)
        {
            return result.ErrorDetails?.Status switch
            {
                404 => NotFound(result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                _ => BadRequest(result.Message)
            };
        }
        return Ok();
    }
}
