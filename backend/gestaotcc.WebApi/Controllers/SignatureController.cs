using System.Security.Claims;
using gestaotcc.Application.UseCases.Signature;
using gestaotcc.Domain.Dtos.Signature;
using gestaotcc.WebApi.InputModel;
using gestaotcc.WebApi.ResponseModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace gestaotcc.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class SignatureController(TccFilesUseCase files) : ControllerBase
{
    /// <summary>
    /// Busca todas as assinaturas pendentes
    /// </summary>
    /// <remarks>
    /// Consultas pessoais usam a identidade autenticada; a fila ampla exige papel de gestão e escopo autorizado.
    /// </remarks>
    /// <param name="userId">Filtro opcional disponível para papéis de gestão</param>
    [Authorize]
    [HttpGet("pending")]
    public async Task<ActionResult<List<FindAllPendingSignatureDTO>>> FindAllPendingSignatures([FromQuery] long? userId,
        [FromServices] FindAllPendingSignaturesUseCase findAllPendingSignaturesUseCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var authenticatedUserId) || authenticatedUserId <= 0)
            return Unauthorized();

        var roles = User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var canViewScopedQueue = roles.Overlaps(["ADMIN", "COORDINATOR", "SUPERVISOR"]);
        var requiresCampusScope = roles.Overlaps(["COORDINATOR", "SUPERVISOR"]);

        var campiIdClaim = User.FindFirst("campiCourseId")?.Value;
        long parsedCampiCourseId = 0;
        var hasCampusScope = long.TryParse(campiIdClaim, out parsedCampiCourseId) && parsedCampiCourseId > 0;
        if (requiresCampusScope && !hasCampusScope) return Forbid();
        if (!hasCampusScope) parsedCampiCourseId = 0;

        // Personal queries always use the authenticated user. Management roles may query
        // the broader queue, which remains constrained by their validated campus scope.
        var effectiveUserId = canViewScopedQueue
            ? userId == authenticatedUserId ? authenticatedUserId : userId
            : authenticatedUserId;

        var useCaseResult = await findAllPendingSignaturesUseCase.Execute(effectiveUserId, parsedCampiCourseId);
        return Ok(useCaseResult.Data);
    }

    /// <summary>
    /// Assinar um documento
    /// </summary>
    [Authorize]
    [HttpPost]
    [RequestSizeLimit(SignSignatureUseCase.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = SignSignatureUseCase.MaxFileBytes)]
    public async Task<ActionResult<MessageSuccessResponseModel>> SignSignature([FromForm] SignSignatureInputModel data,
        [FromServices] SignSignatureUseCase signSignatureUseCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var authenticatedUserId) || authenticatedUserId != data.UserId)
            return Forbid();

        if (data.File.Length > SignSignatureUseCase.MaxFileBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        using var memoryStream = new System.IO.MemoryStream();
        await data.File.CopyToAsync(memoryStream);
        var fileBuffer = memoryStream.ToArray();
        
        var dto = new SignSignatureDTO(
            data.TccId, 
            data.DocumentId, 
            data.UserId, 
            fileBuffer,
            (double)fileBuffer.Length / (1024 * 1024),
            data.File.ContentType,
            data.File.FileName,
            data.ScheduleDate,
            data.ScheduleTime,
            data.ScheduleLocation
            );
        
        var useCaseResult = await signSignatureUseCase.Execute(dto);
        if (useCaseResult.IsFailure)
        {
            
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            return useCaseResult.ErrorDetails?.Status is 409
                ? Conflict(useCaseResult.ErrorDetails)
                : NotFound(useCaseResult.ErrorDetails);
        }
        
        return Ok(new MessageSuccessResponseModel("Operação realizada com sucesso"));
    }

    /// <summary>
    /// Faz o download do documento
    /// </summary>
    /// <param name="tccId"> Id do tcc</param>
    /// <param name="documentId">Id do documento</param>
    [Authorize]
    [HttpGet("document/download")]
    public async Task<ActionResult> DownloaDocument([FromQuery] long tccId, [FromQuery] long documentId, [FromQuery] string? studentId,
        [FromServices] DownloadDocumentUseCase downloadDocumentUseCase)
    {
        if (!await CanReadDocument(tccId, documentId, studentId)) return NotFound();
        long? parsedStudentId = null;
        if (!string.IsNullOrEmpty(studentId) && studentId != "null" && long.TryParse(studentId, out var parsed))
        {
            parsedStudentId = parsed;
        }
        else if (studentId == "0") 
        {
            parsedStudentId = 0;
        }

        var campiCourseId = User.FindFirst("campiCourseId")?.Value;
        
        long parsedCampiCourseId = 0;
        if (!string.IsNullOrEmpty(campiCourseId))
        {
            long.TryParse(campiCourseId, out parsedCampiCourseId);
        }

        var useCaseResult = await downloadDocumentUseCase.Execute(tccId, documentId, parsedStudentId, parsedCampiCourseId);
        if (useCaseResult.IsFailure)
        {
            
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return useCaseResult.ErrorDetails?.Status is 409
                ? Conflict(useCaseResult.ErrorDetails)
                : NotFound(useCaseResult.ErrorDetails);
        }
        
        return File(useCaseResult.Data.File, "application/octet-stream", useCaseResult.Data.FileName);
    }

    /// <summary>
    /// Faz o download do documento gerando PDF a partir do HTML fornecido
    /// </summary>
    [Authorize]
    [HttpPost("document/download/html")]
    public async Task<ActionResult> DownloadDocumentHtml(
        [FromBody] DownloadDocumentHtmlInputModel input,
        [FromServices] DownloadDocumentUseCase downloadDocumentUseCase)
    {
        if (!await CanReadDocument(input.TccId, input.DocumentId, input.StudentId)) return NotFound();
        var campiCourseId = User.FindFirst("campiCourseId")?.Value;
        if (campiCourseId == null) return Unauthorized();

        var useCaseResult = await downloadDocumentUseCase.Execute(input.TccId, input.DocumentId, input.HtmlContent);
        if (useCaseResult.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            return useCaseResult.ErrorDetails?.Status is 409
                ? Conflict(useCaseResult.ErrorDetails)
                : NotFound(useCaseResult.ErrorDetails);
        }
        
        return File(useCaseResult.Data.File, "application/octet-stream", useCaseResult.Data.FileName);
    }

    /// <summary>
    /// Buscar um documento
    /// </summary>
    /// <remarks>
    /// Obs: A Url tem um tempo de experição de 60 segundos
    /// </remarks>
    /// <param name="tccId">Id do tcc</param>
    /// <param name="documentId">Id do documento</param>
    /// <param name="studentId">Id do estudante</param>
    [Authorize]
    [HttpGet("document")]
    public async Task<ActionResult<FindDocumentDTO>> FindDocument(
        [FromQuery] long tccId, 
        [FromQuery] long documentId,
        [FromQuery] long studentId,
        [FromServices] FindDocumentUseCase findDocumentUseCase)
    {
        if (!await CanReadDocument(tccId, documentId, studentId.ToString())) return NotFound();
        var campiCourseId = User.FindFirst("campiCourseId")?.Value;
        
        long parsedCampiCourseId = 0;
        if (!string.IsNullOrEmpty(campiCourseId))
        {
            long.TryParse(campiCourseId, out parsedCampiCourseId);
        }
        
        var useCaseResult = await findDocumentUseCase.Execute(tccId, documentId, studentId, parsedCampiCourseId, true);
        if (useCaseResult.IsFailure)
        {
            
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return useCaseResult.ErrorDetails?.Status is 409
                ? Conflict(useCaseResult.ErrorDetails)
                : NotFound(useCaseResult.ErrorDetails);
        }
        
        return Ok(useCaseResult.Data);
    }

    /// <summary>
    /// Faz download de todos os documentos do tcc
    /// </summary>
    /// <param name="tccId">Id do tcc</param>
    [Authorize]
    [HttpGet("all/documents/download/{tccId}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> AllDownloadDocuments([FromRoute] long tccId)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId)) return Unauthorized();
        var useCaseResult = await files.DownloadAll(tccId, userId);
        if (useCaseResult.IsFailure)
        {
            
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return StatusCode(useCaseResult.ErrorDetails?.Status ?? 500, useCaseResult.ErrorDetails);
        }
        
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(useCaseResult.Data.File, "application/zip", useCaseResult.Data.FileName);
    }

    private async Task<bool> CanReadDocument(long tccId, long documentId, string? studentId)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId)) return false;
        var tcc = await files.FindAccessible(tccId, userId);
        if (tcc is null || !tcc.Documents.Any(doc => doc.Id == documentId)) return false;
        if (string.IsNullOrEmpty(studentId) || studentId is "null" or "0") return true;
        return long.TryParse(studentId, out var id)
            && tcc.UserTccs.Any(link => link.UserId == id && link.Profile.Role == "STUDENT");
    }
}
