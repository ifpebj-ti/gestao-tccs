using gestaotcc.Application.Factories;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Dtos.Signature;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Enums;
using gestaotcc.Domain.Errors;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Domain.Entities.Document;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.User;
using iText.Kernel.Pdf;
using iText.Signatures;
using System.IO;
using Hangfire;

namespace gestaotcc.Application.UseCases.Signature;

public class SignSignatureUseCase(IDocumentTypeGateway documentTypeGateway, ITccGateway tccGateway, IStorageGateway storageGateway, IEmailGateway emailGateway, IUserGateway userGateway, IAppLoggerGateway<SignSignatureUseCase> logger, IProposalGateway? proposals = null)
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxRequestBytes = MaxFileBytes + 64 * 1024;

    private readonly Dictionary<StepTccType, int> _stepSignatureOrderMap = new()
    {
        { StepTccType.PROPOSAL_REGISTRATION, 1 },
        { StepTccType.START_AND_ORGANIZATION, 2 },
        { StepTccType.DEVELOPMENT_AND_MONITORING, 3 },
        { StepTccType.PREPARATION_FOR_PRESENTATION, 4 },
        { StepTccType.PRESENTATION_AND_EVALUATION, 5 },
        { StepTccType.FINALIZATION_AND_PUBLICATION, 6 },
    };

    private readonly List<string> _signatureQueueByProfile = new()
    {
        RoleType.ADVISOR.ToString(),
        RoleType.BANKING.ToString(),
        RoleType.STUDENT.ToString()
    };

    public async Task<ResultPattern<string>> Execute(SignSignatureDTO data)
    {
        logger.LogInformation("Iniciando processo de assinatura de documento. TccId: {TccId}, DocumentId: {DocumentId}, UserId: {UserId}", data.TccId, data.DocumentId, data.UserId);

        if (data.File.Length == 0 || data.File.Length > MaxFileBytes ||
            data.FileSize > 5 || data.FileContentType != "application/pdf")
        {
            logger.LogWarning("Falha na assinatura para UserId {UserId}: Arquivo inválido. Tamanho: {FileSize}MB, ContentType: {ContentType}", data.UserId, data.FileSize, data.FileContentType);
            return InvalidFileResult();
        }

        return proposals is not null
            ? await proposals.Atomic(() => ExecuteCore(data))
            : await ExecuteCore(data);
    }

    private async Task<ResultPattern<string>> ExecuteCore(SignSignatureDTO data)
    {

        var tcc = await tccGateway.FindTccById(data.TccId);
        var document = tcc?.Documents.FirstOrDefault(item => item.Id == data.DocumentId);
        if (tcc is null || document is null)
            return ResultPattern<string>.FailureResult("Documento indisponível.", 404);

        if (data.OriginalHash is not null && document.FileHash is not null &&
            !string.Equals(data.OriginalHash, document.FileHash, StringComparison.OrdinalIgnoreCase))
            return ResultPattern<string>.FailureResult("O documento mudou. Baixe a versão atual e assine novamente.", 409);

        var user = GetUserInTcc(tcc, document.Id, data.UserId);
        if (user is null)
            return ResultPattern<string>.FailureResult("Documento indisponível.", 404);

        if (!data.File.AsSpan().StartsWith("%PDF-"u8) || !HasPdfSignature(data.File))
            return InvalidFileResult();

        var allDocumentTypes = await documentTypeGateway.FindAll();

        if (UserAlreadySigned(tcc, data.DocumentId, user.Id))
        {
            logger.LogWarning("Falha na assinatura para UserId {UserId}: Usuário já assinou o DocumentId {DocumentId}.", data.UserId, data.DocumentId);
            return InvalidFileResult();
        }

        var expectedPrefix = document.DocumentType.Name.Split('-')[0];
        var expectedNameNormalized = new string(RemoveDiacritics(expectedPrefix).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        
        var receivedNameNormalized = new string(RemoveDiacritics(System.Uri.UnescapeDataString(data.FileName ?? "")).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        if (string.IsNullOrEmpty(receivedNameNormalized) || !receivedNameNormalized.Contains(expectedNameNormalized))
        {
            logger.LogWarning("Falha na assinatura para UserId {UserId}: Nome do arquivo inválido. Esperado conter '{ExpectedName}', recebido '{ReceivedName}'", data.UserId, document.DocumentType.Name, data.FileName);
            return ResultPattern<string>.FailureResult(
                "O documento enviado não corresponde ao documento esperado. Verifique se você anexou o arquivo correto.",
                400
            );
        }
        
        try
        {
            using var stream = new MemoryStream(data.File);
            using var pdfReader = new PdfReader(stream);
            using var pdfDoc = new PdfDocument(pdfReader);
            var strategy = new iText.Kernel.Pdf.Canvas.Parser.Listener.SimpleTextExtractionStrategy();
            string extractedText = iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdfDoc.GetFirstPage(), strategy);
            
            var extractedTextNormalized = new string(RemoveDiacritics(extractedText).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            
            if (!extractedTextNormalized.Contains(expectedNameNormalized))
            {
                logger.LogWarning("Falha na assinatura para UserId {UserId}: O conteúdo do PDF não contém o cabeçalho esperado '{ExpectedPrefix}'.", data.UserId, expectedPrefix);
                return ResultPattern<string>.FailureResult(
                    $"O conteúdo do documento enviado não corresponde ao cabeçalho esperado ({expectedPrefix.Trim()}). Documento inválido.",
                    400
                );
            }

            if (expectedPrefix.Trim().ToUpperInvariant() == "ANEXO VIII")
            {
                if (!string.IsNullOrWhiteSpace(data.ScheduleDate) && !string.IsNullOrWhiteSpace(data.ScheduleTime) && !string.IsNullOrWhiteSpace(data.ScheduleLocation))
                {
                    if (DateTime.TryParse($"{data.ScheduleDate} {data.ScheduleTime}", out var parsedDate))
                    {
                        var scheduledDate = DateTime.SpecifyKind(parsedDate, DateTimeKind.Utc);
                        if (tcc.TccSchedule == null)
                        {
                            tcc.TccSchedule = new gestaotcc.Domain.Entities.TccSchedule.TccScheduleEntity
                            {
                                ScheduledDate = scheduledDate,
                                Location = data.ScheduleLocation,
                                TccId = tcc.Id
                            };
                        }
                        else
                        {
                            tcc.TccSchedule.ScheduledDate = scheduledDate;
                            tcc.TccSchedule.Location = data.ScheduleLocation;
                        }
                        logger.LogInformation("Agendamento atualizado via dados enviados no formulário de assinatura. TccId: {TccId}", tcc.Id);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao extrair texto do PDF para validação. DocumentId: {DocumentId}", data.DocumentId);
            return ResultPattern<string>.FailureResult("Falha ao ler o conteúdo do documento PDF.", 400);
        }

        if (!UserCanSignDocument(user, tcc, document))
        {
            logger.LogWarning("Falha na assinatura para UserId {UserId}: Usuário não tem permissão para assinar o DocumentId {DocumentId}.", data.UserId, data.DocumentId);
            return InvalidFileResult();
        }
        
        logger.LogInformation("Validações bem-sucedidas. Adicionando assinatura do UserId {UserId} ao DocumentId {DocumentId}.", user.Id, document.Id);
        document.Signatures.Add(SignatureFactory.CreateSignature(user));
        document.FileHash = DocumentIntegrityHelper.ComputeSha256(data.File);

        var advisorChange = tcc.AdvisorChanges?.FirstOrDefault(ac => ac.DocumentId == document.Id);
        if (advisorChange != null)
        {
            var isAnexoV = document.DocumentType.Name.Contains("ANEXO V -") || advisorChange.RequesterRole == "ADVISOR";

            if (isAnexoV && user.Id == advisorChange.CurrentAdvisorId)
            {
                var students = tcc.UserTccs
                    .Where(ut => ut.Profile.Role == RoleType.STUDENT.ToString())
                    .Select(ut => ut.User)
                    .ToList();

                foreach (var studentUser in students)
                {
                    try
                    {
                        var details = new List<SendPendingSignatureDetailsDTO> { new SendPendingSignatureDetailsDTO(document.DocumentType.Name, null) };
                        var emailDto = EmailFactory.CreateSendEmailDTO(new SendPendingSignatureDTO(studentUser.Email, studentUser.Name, details, tcc.Title ?? string.Empty));
                        await emailGateway.Send(emailDto);
                        logger.LogInformation("Notificação de assinatura pendente do Anexo V enviada para o estudante {Email}", studentUser.Email);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Erro ao enviar e-mail de notificação de assinatura de afastamento para o estudante {Email}", studentUser.Email);
                    }
                }
            }

            var requiredUserIds = new HashSet<long> { advisorChange.CurrentAdvisorId };
            foreach (var st in tcc.UserTccs.Where(ut => ut.Profile.Role == RoleType.STUDENT.ToString()))
            {
                requiredUserIds.Add(st.UserId);
            }
            var signedUserIds = document.Signatures.Select(s => s.UserId).ToHashSet();
            var allRequiredPartiesSigned = requiredUserIds.IsSubsetOf(signedUserIds);
            var reachedCoordination = advisorChange.Status == "PENDING_SIGNATURES" && allRequiredPartiesSigned;
            if (reachedCoordination)
            {
                advisorChange.Status = "PENDING_COORDINATION";
                logger.LogInformation("Todas as partes assinaram o termo de alteração de orientador. Status atualizado para PENDING_COORDINATION para TccId {TccId}.", tcc.Id);
                await tccGateway.UpdateAdvisorChange(advisorChange);
            }

            if (!await TryPersistSignatureAsync(tcc, document.Id, user.Id))
                return InvalidFileResult();
            await storageGateway.Send(document.FileName, data.File, data.FileContentType);
            if (reachedCoordination)
            {
                await NotifyCoordination(tcc, document, advisorChange);
            }
            logger.LogInformation("Assinatura do documento de alteração de orientador concluída com sucesso para UserId {UserId}, DocumentId {DocumentId}.", user.Id, document.Id);
            return ResultPattern<string>.SuccessResult();
        }

        if (!Enum.TryParse<StepTccType>(tcc.Step, out var tccStep))
        {
            logger.LogError("Falha na assinatura para TccId {TccId}: A etapa atual '{TccStep}' é inválida.", tcc.Id, tcc.Step);
            return InvalidFileResult();
        }
        if (!_stepSignatureOrderMap.TryGetValue(tccStep, out var currentOrder))
        {
            logger.LogError("Falha na assinatura para TccId {TccId}: A etapa '{TccStep}' não está mapeada para uma ordem de assinatura.", tcc.Id, tcc.Step);
            return InvalidFileResult();
        }

        var documentTypesInStep = allDocumentTypes
            .Where(dt => dt.SignatureOrder == currentOrder)
            .ToList();

        var documentsInStep = tcc.Documents
            .Where(d => documentTypesInStep.Any(dt => dt.Id == d.DocumentTypeId) &&
                        (!IsAdvisorChangeDocumentType(d.DocumentType.Name) ||
                         tcc.AdvisorChanges.Any(ac => ac.DocumentId == d.Id && ac.Status == "PENDING_SIGNATURES")))
            .ToList();

        if (AllDocumentsInStepAreSigned(tcc, documentsInStep))
        {
            var oldStep = tcc.Step;
            if (tccStep == StepTccType.PRESENTATION_AND_EVALUATION)
            {
                var avgGrade = tcc.BankingMembers.Any(m => m.Grade.HasValue)
                    ? tcc.BankingMembers.Where(m => m.Grade.HasValue).Average(m => m.Grade!.Value)
                    : 0;

                var isApproved = avgGrade >= 7.00m;

                if (isApproved)
                {
                    tcc.Step = StepTccType.FINALIZATION_AND_PUBLICATION.ToString();
                    tcc.FinalSubmissionDeadline = DateTime.UtcNow.AddDays(30);
                    logger.LogInformation("Todas as assinaturas da apresentação foram concluídas com aprovação (Média: {Grade}). Avançando para FINALIZATION_AND_PUBLICATION com prazo de 30 dias: {Deadline}.", avgGrade, tcc.FinalSubmissionDeadline);

                    var studentUser = tcc.UserTccs.FirstOrDefault(ut => ut.Profile.Role == RoleType.STUDENT.ToString())?.User;
                    if (studentUser != null)
                    {
                        var templateVars = new Dictionary<string, object>
                        {
                            { "studentName", studentUser.Name },
                            { "tccTitle", tcc.Title ?? string.Empty },
                            { "deadline", tcc.FinalSubmissionDeadline.Value.ToString("dd/MM/yyyy") }
                        };
                        var emailDto = new SendEmailDTO(
                            "",
                            "TCC Aprovado - Prazo para Entrega da Versão Final",
                            studentUser.Email,
                            "FINAL-SUBMISSION-NOTICE",
                            templateVars);

                        try
                        {
                            await emailGateway.Send(emailDto);
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "Erro ao enviar e-mail de aviso da etapa final para {Email}", studentUser.Email);
                        }
                    }
                }
                else
                {
                    tcc.Status = StatusTccType.REJECTED.ToString();
                    logger.LogInformation("Todas as assinaturas da apresentação foram concluídas com reprovação (Média: {Grade}). TCC marcado como REJECTED.", avgGrade);
                }
            }
            else
            {
                tcc.Step = GetNextStep(tccStep);
                logger.LogInformation("Todas as assinaturas da etapa {OldStep} foram concluídas. Avançando TccId {TccId} para a etapa {NewStep}.", oldStep, tcc.Id, tcc.Step);

                if (oldStep == StepTccType.PREPARATION_FOR_PRESENTATION.ToString() && tcc.Step == StepTccType.PRESENTATION_AND_EVALUATION.ToString())
                {
                    var studentUser = tcc.UserTccs.FirstOrDefault(ut => ut.Profile.Role != gestaotcc.Domain.Enums.RoleType.ADVISOR.ToString())?.User;
                    var advisorUser = tcc.UserTccs.FirstOrDefault(ut => ut.Profile.Role == gestaotcc.Domain.Enums.RoleType.ADVISOR.ToString())?.User;
                    
                    if (advisorUser != null)
                    {
                        var templateVars = new Dictionary<string, object> { { "studentName", advisorUser.Name } };
                        var emailDto = new SendEmailDTO(
                            "", 
                            "Agendamento de Defesa Liberado", 
                            advisorUser.Email, 
                            "SCHEDULE-ALLOWED", 
                            templateVars);
                        
                        BackgroundJob.Enqueue(() => emailGateway.Send(emailDto));
                    }
                }
            }
        }
        else
        {
            logger.LogInformation("Assinatura registrada para TccId {TccId}. Ainda existem pendências na etapa atual.", tcc.Id);
        }
        
        logger.LogInformation("Atualizando TCC no banco de dados. TccId: {TccId}", tcc.Id);
        if (!await TryPersistSignatureAsync(tcc, document.Id, user.Id))
            return InvalidFileResult();
        
        logger.LogInformation("Enviando arquivo assinado para o Storage. FileName: {FileName}", document.FileName);
        await storageGateway.Send(document.FileName, data.File, data.FileContentType);
        
        // Notificar o próximo usuário da fila se for ONLY_DOCS (fila única)
        var docType = document.DocumentType;
        var methodType = Enum.Parse<MethoSignatureType>(docType.MethodSignature);
        
        if (methodType == MethoSignatureType.ONLY_DOCS && document.UserId == null)
        {
            var acceptedRoles = docType.Profiles.Select(p => p.Role).ToHashSet();
            var validUserTccs = tcc.UserTccs.Where(ut => acceptedRoles.Contains(ut.Profile.Role)).ToList();
            
            var orderedUserTccs = validUserTccs
                .OrderBy(u => _signatureQueueByProfile.IndexOf(u.Profile.Role))
                .ThenBy(u => u.Id)
                .ToList();

            foreach (var currentUser in orderedUserTccs)
            {
                var alreadySigned = document.Signatures.Any(s => s.UserId == currentUser.User.Id);
                if (alreadySigned) continue;

                var index = orderedUserTccs.IndexOf(currentUser);
                var allPreviousSigned = orderedUserTccs.Take(index)
                    .All(prev => document.Signatures.Any(s => s.UserId == prev.User.Id));

                if (allPreviousSigned)
                {
                    if (currentUser.Profile.Role == gestaotcc.Domain.Enums.RoleType.BANKING.ToString())
                    {
                        logger.LogInformation("Próxima pessoa da fila é da banca (BANKING). O e-mail não será enviado pois eles assinam na mesma tela de avaliação: {UserEmail}", currentUser.User.Email);
                    }
                    else
                    {
                        logger.LogInformation("Enviando e-mail de notificação para a próxima pessoa da fila: {UserEmail}", currentUser.User.Email);
                        var details = new List<SendPendingSignatureDetailsDTO> { new SendPendingSignatureDetailsDTO(docType.Name, null) };
                        
                        var bankingMember = tcc.BankingMembers.FirstOrDefault(m => m.Email == currentUser.User.Email);
                        var token = bankingMember?.AccessToken;
                        
                        var emailDto = EmailFactory.CreateSendEmailDTO(new SendPendingSignatureDTO(currentUser.User.Email, currentUser.User.Name, details, tcc.Title, token));
                        await emailGateway.Send(emailDto);
                    }
                    break;
                }
            }
        }
        
        logger.LogInformation("Processo de assinatura concluído com sucesso para UserId {UserId}, DocumentId {DocumentId}.", data.UserId, data.DocumentId);
        return ResultPattern<string>.SuccessResult();
    }

    private async Task NotifyCoordination(TccEntity tcc, DocumentEntity document, gestaotcc.Domain.Entities.TccAdvisorChange.TccAdvisorChangeEntity advisorChange)
    {
        var courseId = tcc.UserTccs
            .Where(ut => ut.Profile.Role == RoleType.STUDENT.ToString())
            .Select(ut => ut.User.CampiCourseId)
            .FirstOrDefault(id => id.HasValue);

        if (!courseId.HasValue)
        {
            logger.LogWarning("Sem curso associado aos estudantes do TCC {TccId}; notificação da solicitação assinada não enviada.", tcc.Id);
            return;
        }

        var recipients = new List<UserEntity>();
        try
        {
            foreach (var role in new[] { RoleType.COORDINATOR, RoleType.SUPERVISOR })
            {
                var users = await userGateway.FindAllByFilter(
                    new gestaotcc.Domain.Dtos.User.UserFilterDTO(null, null, null, role.ToString()),
                    courseId.Value);
                recipients.AddRange(users.Where(u => u.Status == "ACTIVE" && !string.IsNullOrWhiteSpace(u.Email)));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao localizar coordenação/supervisão do curso {CourseId} para o TCC {TccId}.", courseId.Value, tcc.Id);
            return;
        }

        var isAdvisorDeparture = advisorChange.RequesterRole == RoleType.ADVISOR.ToString();
        var requesterName = isAdvisorDeparture
            ? advisorChange.CurrentAdvisor?.Name ?? "Orientador(a)"
            : tcc.UserTccs.FirstOrDefault(ut => ut.UserId == advisorChange.RequesterUserId)?.User.Name ?? "Estudante";
        var requestType = isAdvisorDeparture ? "afastamento de orientação" : "substituição de orientação";

        foreach (var recipient in recipients.DistinctBy(u => u.Email.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var email = new SendEmailDTO(
                "",
                $"Solicitação assinada aguardando coordenação - {tcc.Title}",
                recipient.Email,
                "ADVISOR-CHANGE-COORDINATION",
                new Dictionary<string, object>
                {
                    ["recipientName"] = recipient.Name,
                    ["tccTitle"] = tcc.Title ?? string.Empty,
                    ["documentName"] = document.DocumentType.Name,
                    ["requestType"] = requestType,
                    ["requesterName"] = requesterName
                });

            try
            {
                var result = await emailGateway.Send(email);
                if (!result.IsSuccess)
                {
                    logger.LogError("Falha ao enviar aviso de solicitação assinada para {Email}, TCC {TccId}: {ErrorMessage}",
                        recipient.Email, tcc.Id, result.Message);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erro ao enviar aviso de solicitação assinada para {Email}, TCC {TccId}.", recipient.Email, tcc.Id);
            }
        }

        if (recipients.Count == 0)
        {
            logger.LogWarning("Nenhum Coordenador ou Supervisor ativo com e-mail foi encontrado para o curso {CourseId}, TCC {TccId}.", courseId.Value, tcc.Id);
        }
    }

    private static bool HasPdfSignature(byte[] file)
    {
        try
        {
            using var stream = new MemoryStream(file);
            using var pdfReader = new PdfReader(stream);
            using var pdfDoc = new PdfDocument(pdfReader);
            var signUtil = new SignatureUtil(pdfDoc);
            
            return signUtil.GetSignatureNames().Count > 0;
        }
        catch
        {
            return false;
        }
    }

    private static ResultPattern<string> InvalidFileResult()
    {
        return ResultPattern<string>.FailureResult(
            "Erro ao realizar upload. Por favor verifique o tamanho, o tipo e se já enviou o arquivo enviado e tente novamente.",
            409
        );
    }

    private static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        
        string comAcentos = "áàãâäéèêëíìîïóòõôöúùûüçÁÀÃÂÄÉÈÊËÍÌÎÏÓÒÕÔÖÚÙÛÜÇ";
        string semAcentos = "aaaaaeeeeiiiiooooouuuucAAAAAEEEEIIIIOOOOOUUUUC";
        
        for (int i = 0; i < comAcentos.Length; i++)
        {
            text = text.Replace(comAcentos[i].ToString(), semAcentos[i].ToString());
        }
        
        return text;
    }

    private static UserEntity? GetUserInTcc(TccEntity tcc, long documentId, long userId)
    {
        var utUser = tcc.UserTccs.FirstOrDefault(ut => ut.UserId == userId && ut.User?.Id == userId)?.User;
        if (utUser != null) return utUser;

        return tcc.AdvisorChanges?.FirstOrDefault(change =>
            change.DocumentId == documentId &&
            change.Status == "PENDING_SIGNATURES" &&
            change.CurrentAdvisorId == userId &&
            change.CurrentAdvisor?.Id == userId)?.CurrentAdvisor;
    }

    private async Task<bool> TryPersistSignatureAsync(TccEntity tcc, long documentId, long userId)
    {
        try
        {
            await tccGateway.Update(tcc);
            return true;
        }
        catch (DuplicateSignatureException)
        {
            logger.LogWarning("Falha na assinatura para UserId {UserId}: Assinatura duplicada detectada no banco para DocumentId {DocumentId}.", userId, documentId);
            return false;
        }
    }

    private static bool UserAlreadySigned(TccEntity tcc, long documentId, long userId)
    {
        return tcc.Documents
            .Any(doc => doc.Id == documentId && doc.Signatures.Any(sig => sig.UserId == userId));
    }

    private static bool IsAdvisorChangeDocumentType(string? name) =>
        name?.Contains("ANEXO V -", StringComparison.OrdinalIgnoreCase) == true ||
        name?.Contains("ANEXO IX", StringComparison.OrdinalIgnoreCase) == true;

    private bool AllDocumentsInStepAreSigned(TccEntity tcc, List<DocumentEntity> documents)
    {
        if (TccApprovalPolicy.HasIncompatibleSignatureRoles(tcc))
            return false;

        foreach (var document in documents)
        {
            var docType = document.DocumentType;
            var method = Enum.Parse<MethoSignatureType>(docType.MethodSignature);
            var acceptedRoles = docType.Profiles.Select(p => p.Role).ToHashSet();
            
            var validUserTccs = tcc.UserTccs
                .Where(ut => acceptedRoles.Contains(ut.Profile.Role))
                .ToList();
            
            if (method == MethoSignatureType.NOT_ONLY_DOCS)
            {
                var expectedUserIds = new HashSet<long>();

                foreach (var ut in validUserTccs)
                {
                    var role = ut.Profile.Role;
                    var userId = ut.User.Id;

                    if (role == RoleType.STUDENT.ToString())
                    {
                        if (document.UserId.HasValue && document.UserId == userId)
                        {
                            expectedUserIds.Add(userId);
                        }
                    }
                    else
                    {
                        expectedUserIds.Add(userId);
                    }
                }

                var signedUserIds = document.Signatures.Select(s => s.User.Id).ToHashSet();
                
                if (!expectedUserIds.IsSubsetOf(signedUserIds))
                {
                    return false;
                }
            }
            else
            {
                var expectedUserIds = validUserTccs.Select(ut => ut.User.Id).ToHashSet();
                
                if (document.UserId.HasValue)
                {
                    var targetUserId = document.UserId.Value;
                    expectedUserIds.RemoveWhere(id => id != targetUserId);
                }

                var signedUserIds = document.Signatures.Select(s => s.User.Id).ToHashSet();

                if (!expectedUserIds.IsSubsetOf(signedUserIds))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private string GetNextStep(StepTccType currentStep)
    {
        var nextOrder = _stepSignatureOrderMap[currentStep] + 1;
        var nextStep = _stepSignatureOrderMap
            .FirstOrDefault(kv => kv.Value == nextOrder).Key;

        return nextStep.ToString();
    }
    
    private bool UserCanSignDocument(UserEntity user, TccEntity tcc, DocumentEntity document)
    {
        if (TccApprovalPolicy.HasIncompatibleSignatureRoles(tcc, user.Id))
            return false;

        var advisorChange = tcc.AdvisorChanges?.FirstOrDefault(ac => ac.DocumentId == document.Id);
        if (advisorChange != null)
        {
            bool isStudent = tcc.UserTccs.Any(ut => ut.UserId == user.Id && ut.Profile.Role == RoleType.STUDENT.ToString());
            bool isCurrentAdvisor = advisorChange.CurrentAdvisorId == user.Id;
            var isAnexoV = document.DocumentType.Name.Contains("ANEXO V -") || advisorChange.RequesterRole == "ADVISOR";
            if (isAnexoV && isStudent)
            {
                var advisorSigned = document.Signatures.Any(s => s.UserId == advisorChange.CurrentAdvisorId);
                if (!advisorSigned)
                    return false;
            }

            return isStudent || isCurrentAdvisor;
        }

        var allowedRoles = document.DocumentType.Profiles.Select(p => p.Role).ToHashSet();
        var userTcc = tcc.UserTccs.FirstOrDefault(ut => ut.User.Id == user.Id && allowedRoles.Contains(ut.Profile.Role));
        if (userTcc == null) return false;

        var profile = userTcc.Profile;
        if (!allowedRoles.Contains(profile.Role))
            return false;

        var method = Enum.Parse<MethoSignatureType>(document.DocumentType.MethodSignature);
        
        if (document.DocumentType.SignatureOrder == 5)
        {
            var allGraded = tcc.BankingMembers.Any() && tcc.BankingMembers.All(m => m.Grade.HasValue);
            if (!allGraded) return false;
        }

        if (method == MethoSignatureType.ONLY_DOCS && document.UserId == null)
        {
            var validUserTccs = tcc.UserTccs.Where(ut => allowedRoles.Contains(ut.Profile.Role)).ToList();
            
            var orderedUserTccs = validUserTccs
                .OrderBy(u => _signatureQueueByProfile.IndexOf(u.Profile.Role))
                .ThenBy(u => u.Id)
                .ToList();

            var index = orderedUserTccs.FindIndex(u => u.User.Id == user.Id);
            if (index > 0)
            {
                var allPreviousSigned = orderedUserTccs.Take(index)
                    .All(prev => document.Signatures.Any(s => s.UserId == prev.User.Id));
                if (!allPreviousSigned)
                    return false;
            }
        }
        else if (method == MethoSignatureType.NOT_ONLY_DOCS)
        {
            if (profile.Role == RoleType.STUDENT.ToString())
            {
                if (document.UserId.HasValue && document.UserId.Value != user.Id)
                    return false;
            }
        }

        return true;
    }
}
