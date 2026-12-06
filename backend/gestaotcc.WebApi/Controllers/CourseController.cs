using gestaotcc.Application.UseCases;
using gestaotcc.Application.UseCases.Course;
using gestaotcc.Domain.Dtos.Course;
using gestaotcc.WebApi.Validators;
using gestaotcc.WebApi.Validators.Course;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace gestaotcc.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class CourseController : ControllerBase
{
    [Authorize(Roles = "ADMIN")]
    [HttpPost]
    public async Task<ActionResult> CreateCourse(
        [FromServices] CreateCourseUseCase createCourseUseCase,
        [FromBody] CreateCourseDTO dto)
    {
        var validation = await new CreateCourseValidator().ValidateAsync(dto);
        if (!validation.IsValid) throw new ValidatorException(validation.ToString());
        var actorId = User.FindFirst("userId")?.Value;
        if (actorId is null) return Unauthorized();
        var result = await createCourseUseCase.Execute(dto, new AuditActor(actorId, HttpContext.TraceIdentifier));
        if (result.IsFailure) return StatusCode(result.ErrorDetails?.Status ?? StatusCodes.Status400BadRequest, result.ErrorDetails);
        return Ok();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("{id}")]
    public async Task<ActionResult> UpdateCourse(
        [FromServices] UpdateCourseUseCase updateCourseUseCase,
        [FromRoute] long id,
        [FromBody] CreateCourseDTO dto)
    {
        var input = new UpdateCourseDTO(id, dto.Name, dto.Level);
        var validation = await new UpdateCourseValidator().ValidateAsync(input);
        if (!validation.IsValid) throw new ValidatorException(validation.ToString());
        var actorId = User.FindFirst("userId")?.Value;
        if (actorId is null) return Unauthorized();
        var result = await updateCourseUseCase.Execute(input, new AuditActor(actorId, HttpContext.TraceIdentifier));
        if (result.IsFailure) return StatusCode(result.ErrorDetails?.Status ?? StatusCodes.Status400BadRequest, result.ErrorDetails);
        return Ok();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteCourse(
        [FromServices] DeleteCourseUseCase deleteCourseUseCase,
        [FromRoute] long id)
    {
        var result = await deleteCourseUseCase.Execute(id);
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
