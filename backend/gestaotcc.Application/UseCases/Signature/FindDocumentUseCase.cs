using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Signature;
using gestaotcc.Domain.Dtos.User;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;
using gestaotcc.Domain.Enums;
using gestaotcc.Domain.Errors;
using Scriban;

namespace gestaotcc.Application.UseCases.Signature;

public class FindDocumentUseCase(
    ITccGateway tccGateway, 
    IStorageGateway storageGateway, 
    IUserGateway userGateway, 
    IITextGateway iTextGateway,
    IAppLoggerGateway<FindDocumentUseCase> logger)
{
    public virtual async Task<ResultPattern<FindDocumentDTO>> Execute(long tccId, long documentId, long? studentId, long campiCourseId, bool returnSignedPdfIfAvailable = false)
    {
        logger.LogInformation("Iniciando busca de documento para TccId: {TccId}, DocumentId: {DocumentId}, StudentId: {StudentId}", tccId, documentId, studentId);
        
        var tcc = await tccGateway.FindTccById(tccId);
        if (tcc is null)
        {
            logger.LogWarning("Falha na busca: TCC não encontrado para o TccId: {TccId}", tccId);
            return ResultPattern<FindDocumentDTO>.FailureResult("Erro ao realizar download do documento", 404);
        }
        
        logger.LogInformation("TCC encontrado. TccId: {TccId}", tccId);

        var document = tcc.Documents.FirstOrDefault(doc => doc.Id == documentId);
        if (document is null)
        {
            logger.LogWarning("Falha na busca: Documento não encontrado para o DocumentId: {DocumentId}", documentId);
            return ResultPattern<FindDocumentDTO>.FailureResult("Documento não encontrado", 404);
        }

        var isSign = document.Signatures.Any();
        logger.LogInformation("Verificação de assinatura para DocumentId {DocumentId}: IsSigned = {IsSigned}", documentId, isSign);
        
        var templateDocument = document.DocumentType;
        var documentFileName = document.FileName + ".pdf";

        if (isSign && returnSignedPdfIfAvailable)
        {
            logger.LogInformation("Documento já assinado. Baixando arquivo assinado do Storage.");
            
            // Tenta baixar com .pdf primeiro (legado), se falhar tenta com .html
            byte[] signedBytes;
            try 
            {
                signedBytes = await storageGateway.Download(documentFileName, true);
            }
            catch 
            {
                var htmlFileName = document.FileName + ".html";
                signedBytes = await storageGateway.Download(htmlFileName, true);
            }

            if (!DocumentIntegrityHelper.VerifySha256(signedBytes, document.FileHash))
            {
                logger.LogError("Falha de integridade SHA-256 ao ler documento assinado. DocumentId: {DocumentId}", documentId);
                return ResultPattern<FindDocumentDTO>.FailureResult("Falha na verificação de integridade do documento assinado.", 409);
            }
            
            var documentUrlBase64 = Convert.ToBase64String(signedBytes);
            
            // Detecta se é HTML (começa com '<' ou 'PGh0' em base64)
            bool isActuallyHtml = documentUrlBase64.StartsWith("PGh0") || documentUrlBase64.StartsWith("PCFET0");
            
            return ResultPattern<FindDocumentDTO>.SuccessResult(new FindDocumentDTO(documentUrlBase64, isActuallyHtml));
        }
        else
        {
            logger.LogInformation("Documento não assinado. Retornando HTML gerado pelo Scriban.");
            
            var supervisorsUser = await userGateway.FindAllByFilter(new UserFilterDTO(null, null, null, RoleType.SUPERVISOR.ToString()), campiCourseId);
            var onlySupervisorUser = supervisorsUser
                .FirstOrDefault(u => u.Profile.Any(p => p.Role != RoleType.COORDINATOR.ToString() && p.Role != RoleType.ADMIN.ToString() && p.Role == RoleType.SUPERVISOR.ToString()));
            
            var directory = Directory.GetCurrentDirectory();
            var templatePath = Path.Combine(directory, "Templates", "Documents", $"{templateDocument.Name}.html");

            if (!File.Exists(templatePath))
            {
                var files = Directory.GetFiles(Path.Combine(directory, "Templates", "Documents"), "*.html");
                var prefix = templateDocument.Name.Split('-')[0].Trim();
                var matchingFile = files.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Contains(prefix, StringComparison.OrdinalIgnoreCase));
                if (matchingFile != null)
                {
                    templatePath = matchingFile;
                }
                else
                {
                    logger.LogWarning("Template HTML não encontrado no caminho: {TemplatePath}. Tentando arquivo padrão.", templatePath);
                    templatePath = Path.Combine(directory, "Templates", "Documents", "default-template.html");
                }
            }

            var htmlContent = await File.ReadAllTextAsync(templatePath);

            var templateData = BuildTemplateVariables(studentId, tcc, templateDocument, tcc.UserTccs, onlySupervisorUser!, documentId);

            var template = Template.Parse(htmlContent);
            var renderedHtml = template.Render(templateData);

            return ResultPattern<FindDocumentDTO>.SuccessResult(new FindDocumentDTO(renderedHtml, true));
        }
    }

    private Dictionary<string, object> BuildTemplateVariables(
        long? studentUserId,
        TccEntity tcc,
        DocumentTypeEntity documentTypeEntity,
        ICollection<UserTccEntity> usersTccEntity,
        UserEntity supervisorUser,
        long documentId)
    {
        var advisor = usersTccEntity.FirstOrDefault(ut => ut.Profile.Role == RoleType.ADVISOR.ToString())?.User;
        var student = usersTccEntity.FirstOrDefault(ut => ut.UserId == studentUserId)?.User 
                      ?? usersTccEntity.FirstOrDefault(ut => ut.Profile.Role == RoleType.STUDENT.ToString())?.User
                      ?? usersTccEntity.FirstOrDefault(ut => ut.Profile.Role != RoleType.ADVISOR.ToString() && ut.Profile.Role != "BANKING")?.User;
        var students = usersTccEntity
            .Where(ut => ut.Profile.Role == RoleType.STUDENT.ToString())
            .Select(ut => ut.User)
            .ToList();
        if (!students.Any() && student != null)
        {
            students.Add(student);
        }

        var tccTitle = tcc.Title ?? string.Empty;
        var tccSchedule = tcc.TccSchedule;
        var nowDate = DateTime.Now;

        var semester = (tcc.CreationDate.Month <= 6) ? 1 : 2;
        var formattedSemester = $"{tcc.CreationDate.Year}.{semester}";

        string[] mesesPtBr = { 
            "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", 
            "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro" 
        };

        var (tccTitle1, tccTitle2) = SplitTitle(tccTitle, 78);

        var encoder = HtmlEncoder.Default;

        var dict = new Dictionary<string, object>
        {
            { "nome_orientador", encoder.Encode(advisor?.Name ?? "") },
            { "curso_orientador", encoder.Encode(advisor?.CampiCourse?.Course.Name ?? "") },
            { "universidade_curso_orientador", encoder.Encode(advisor?.CampiCourse?.Campi.City ?? "") },
            { "universidade_orientador", encoder.Encode(advisor?.CampiCourse?.Campi.Name ?? "") },
            { "email_orientador", encoder.Encode(advisor?.Email ?? "") },
            { "telefone_orientador", encoder.Encode(advisor?.Phone ?? "") },
            { "titulo_orientador", encoder.Encode(advisor?.Titration ?? "") },
            
            { "nome_orientando", encoder.Encode(student?.Name ?? "") },
            { "curso_orientando", encoder.Encode(student?.CampiCourse?.Course.Name ?? "") },
            { "turma_orientando", encoder.Encode(student?.UserClass ?? "") },
            { "ano_orientando", encoder.Encode(formattedSemester) },
            { "turno_orientando", encoder.Encode(student?.Shift ?? "") },
            { "email_orientando", encoder.Encode(student?.Email ?? "") },
            { "telefone_orientando", encoder.Encode(student?.Phone ?? "") },
            { "matricula_orientando", encoder.Encode(student?.Registration ?? "") },
            { "universidade_cidade_orientando", encoder.Encode(student?.CampiCourse?.Campi.City ?? "") },

            { "curso_supervisor", encoder.Encode(supervisorUser?.CampiCourse?.Course.Name ?? "") },
            { "universidade_supervisor", encoder.Encode(supervisorUser?.CampiCourse?.Campi.City ?? "") },
            
            { "titulo_tcc", encoder.Encode(tccTitle) },
            { "titulo_tcc_1", encoder.Encode(tccTitle1) },
            { "titulo_tcc_2", encoder.Encode(tccTitle2) },
            { "orientandos", encoder.Encode(string.Join(", ", students.Select(s => s.Name ?? ""))) },

            { "dia_apresentacao", encoder.Encode(tccSchedule?.ScheduledDate.Day.ToString() ?? "") },
            { "mes_apresentacao", encoder.Encode(tccSchedule?.ScheduledDate.Month.ToString() ?? "") },
            { "ano_apresentacao", encoder.Encode(tccSchedule?.ScheduledDate.Year.ToString() ?? "") },
            { "hora_apresentacao", encoder.Encode(tccSchedule?.ScheduledDate.Hour.ToString() ?? "") },
            { "minuto_apresentacao", encoder.Encode(tccSchedule?.ScheduledDate.Minute.ToString() ?? "") },
            { "local_apresentacao", encoder.Encode(tccSchedule?.Location ?? "") },
            { "data_apresentacao", encoder.Encode(tccSchedule?.ScheduledDate.ToString("dd/MM/yyyy") ?? "") },

            { "cidade", encoder.Encode(student?.CampiCourse?.Campi.City ?? advisor?.CampiCourse?.Campi.City ?? "") },
            { "dia", encoder.Encode(nowDate.Day.ToString()) },
            { "mes", encoder.Encode(mesesPtBr[nowDate.Month - 1]) },
            { "ano", encoder.Encode(nowDate.Year.ToString()) },

            { "students", students.Select(s => new {
                name = encoder.Encode(s.Name ?? ""),
                course = encoder.Encode(s.CampiCourse?.Course.Name ?? ""),
                user_class = encoder.Encode(s.UserClass ?? ""),
                semester_year = encoder.Encode(formattedSemester),
                shift = encoder.Encode(s.Shift ?? ""),
                email = encoder.Encode(s.Email ?? ""),
                phone = encoder.Encode(s.Phone ?? "")
            }).ToList() }
        };

        var brasaoPath = Path.Combine(Directory.GetCurrentDirectory(), "Templates", "Documents", "brasao.png");
        var brasaoSrc = "";
        if (File.Exists(brasaoPath))
        {
            var brasaoBytes = File.ReadAllBytes(brasaoPath);
            brasaoSrc = $"data:image/png;base64,{Convert.ToBase64String(brasaoBytes)}";
        }
        dict["BRASAO_SRC"] = brasaoSrc;
        dict["brasao_src"] = brasaoSrc;

        var advisorChange = tcc.AdvisorChanges?.FirstOrDefault(ac => ac.DocumentId == documentId)
            ?? tcc.AdvisorChanges?.OrderByDescending(ac => ac.CreatedAt).FirstOrDefault();

        var currentAdvisorUser = advisorChange?.CurrentAdvisor ?? advisor;
        var suggestedAdvisorUser = advisorChange?.SuggestedAdvisor;
        var changeReason = advisorChange?.Reason ?? "";

        var campusName = encoder.Encode(student?.CampiCourse?.Campi.Name ?? advisor?.CampiCourse?.Campi.Name ?? "Belo Jardim");
        var campusCity = encoder.Encode(student?.CampiCourse?.Campi.City ?? advisor?.CampiCourse?.Campi.City ?? "Belo Jardim");
        var currAdvisorName = encoder.Encode(currentAdvisorUser?.Name ?? "");
        var currAdvisorSiape = encoder.Encode(currentAdvisorUser?.SIAPE ?? currentAdvisorUser?.Registration ?? "");
        var studentName = encoder.Encode(student?.Name ?? "");
        var studentMatricula = encoder.Encode(student?.Registration ?? "");
        var courseName = encoder.Encode(student?.CampiCourse?.Course.Name ?? advisor?.CampiCourse?.Course.Name ?? "");
        var suggAdvisorName = encoder.Encode(suggestedAdvisorUser?.Name ?? "A definir");
        var suggAdvisorSiape = encoder.Encode(suggestedAdvisorUser?.SIAPE ?? suggestedAdvisorUser?.Registration ?? "A definir");

        dict["CAMPUS_NOME"] = campusName;
        dict["campus_nome"] = campusName;
        dict["CAMPUS_CIDADE"] = campusCity;
        dict["campus_cidade"] = campusCity;
        dict["ORIENTADOR_NOME"] = currAdvisorName;
        dict["orientador_nome"] = currAdvisorName;
        dict["ORIENTADOR_SIAPE"] = currAdvisorSiape;
        dict["orientador_siape"] = currAdvisorSiape;
        dict["ESTUDANTE_NOME"] = studentName;
        dict["estudante_nome"] = studentName;
        dict["ESTUDANTE_MATRICULA"] = studentMatricula;
        dict["estudante_matricula"] = studentMatricula;
        dict["CURSO_NOME"] = courseName;
        dict["curso_nome"] = courseName;
        dict["TCC_TITULO"] = encoder.Encode(tccTitle);
        dict["tcc_titulo"] = encoder.Encode(tccTitle);
        dict["MOTIVO_AFASTAMENTO"] = encoder.Encode(changeReason);
        dict["motivo_afastamento"] = encoder.Encode(changeReason);
        dict["MOTIVO_SUBSTITUICAO"] = encoder.Encode(changeReason);
        dict["motivo_substituicao"] = encoder.Encode(changeReason);
        dict["ORIENTADOR_SUBSTITUTO_NOME"] = suggAdvisorName;
        dict["orientador_substituto_nome"] = suggAdvisorName;
        dict["ORIENTADOR_SUBSTITUTO_SIAPE"] = suggAdvisorSiape;
        dict["orientador_substituto_siape"] = suggAdvisorSiape;
        dict["DATA_GERACAO"] = encoder.Encode(nowDate.ToString("dd/MM/yyyy HH:mm"));
        dict["data_geracao"] = dict["DATA_GERACAO"];
        dict["DIA"] = encoder.Encode(nowDate.Day.ToString("00"));
        dict["MES"] = encoder.Encode(mesesPtBr[nowDate.Month - 1]);
        dict["ANO"] = encoder.Encode(nowDate.Year.ToString());

        for (int i = 1; i <= 3; i++)
        {
            dict[$"oral_{i}"] = "";
            dict[$"textual_{i}"] = "";
            dict[$"parecer_final_{i}"] = "";

            dict[$"oral_postura_{i}"] = "";
            dict[$"oral_usoTempo_{i}"] = "";
            dict[$"oral_usoAudiovisual_{i}"] = "";
            dict[$"oral_dominioAssunto_{i}"] = "";
            dict[$"oral_clarezaComunicacao_{i}"] = "";
            dict[$"oral_exposicaoIdeias_{i}"] = "";
            dict[$"oral_articulacao_{i}"] = "";

            dict[$"textual_relevanciaTema_{i}"] = "";
            dict[$"textual_clarezaObjetividade_{i}"] = "";
            dict[$"textual_coerencia_{i}"] = "";
            dict[$"textual_desenvolvimento_{i}"] = "";
            dict[$"textual_originalidade_{i}"] = "";
            dict[$"textual_conteudoCientifico_{i}"] = "";
            dict[$"textual_referencias_{i}"] = "";
            dict[$"textual_conclusoes_{i}"] = "";
            dict[$"textual_normatizacao_{i}"] = "";
        }
        
        dict["total_oral"] = "";
        dict["total_textual"] = "";
        dict["nota_final"] = "";
        dict["parecer_final"] = "";

        if (tcc.BankingMembers != null && tcc.BankingMembers.Any(m => m.Grade.HasValue))
        {
            var avaliacoes = tcc.BankingMembers.Where(m => m.Grade.HasValue).ToList();
            decimal sumOral = 0m, sumTextual = 0m;
            int countOral = 0, countTextual = 0;

            for (int i = 0; i < avaliacoes.Count; i++)
            {
                var member = avaliacoes[i];
                decimal memberOral = 0m;
                decimal memberTextual = 0m;
                int idx = i + 1;

                if (!string.IsNullOrEmpty(member.EvaluationDetails))
                {
                    try
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(member.EvaluationDetails);
                        if (doc.RootElement.TryGetProperty("oral", out var oralObj))
                        {
                            foreach (var prop in oralObj.EnumerateObject())
                            {
                                var valStr = prop.Value.GetString()?.Replace(",", ".");
                                if (decimal.TryParse(valStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var val))
                                {
                                    memberOral += val;
                                    dict[$"oral_{prop.Name}_{idx}"] = encoder.Encode(val.ToString("0.00"));
                                }
                            }
                        }
                        if (doc.RootElement.TryGetProperty("textual", out var textualObj))
                        {
                            foreach (var prop in textualObj.EnumerateObject())
                            {
                                var valStr = prop.Value.GetString()?.Replace(",", ".");
                                if (decimal.TryParse(valStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var val))
                                {
                                    memberTextual += val;
                                    dict[$"textual_{prop.Name}_{idx}"] = encoder.Encode(val.ToString("0.00"));
                                }
                            }
                        }
                    }
                    catch { }
                }
                
                string oralStr = memberOral.ToString("0.00");
                string textualStr = memberTextual.ToString("0.00");

                dict[$"oral_{idx}"] = encoder.Encode(oralStr);
                dict[$"textual_{idx}"] = encoder.Encode(textualStr);

                sumOral += memberOral;
                countOral++;
                sumTextual += memberTextual;
                countTextual++;
            }

            if (countOral > 0) dict["total_oral"] = encoder.Encode(Math.Round(sumOral / countOral, 2).ToString("0.00"));
            if (countTextual > 0) dict["total_textual"] = encoder.Encode(Math.Round(sumTextual / countTextual, 2).ToString("0.00"));
            if (avaliacoes.Any())
            {
                var mediaFinal = Math.Round(avaliacoes.Average(m => m.Grade.Value), 2);
                dict["nota_final"] = encoder.Encode(mediaFinal.ToString("0.00"));

                string parecerTexto = mediaFinal >= 7.00m
                    ? "Aprovado(a) — O discente cumpriu com êxito todos os requisitos de apresentação e avaliação do Trabalho de Conclusão de Curso."
                    : "Reprovado(a) — O discente não atingiu a média mínima exigida (7,0) para aprovação do Trabalho de Conclusão de Curso.";

                dict["parecer_final"] = encoder.Encode(parecerTexto);
                dict["parecer_final_1"] = encoder.Encode(parecerTexto);
                dict["parecer_final_2"] = encoder.Encode(parecerTexto);
                dict["parecer_final_3"] = encoder.Encode(parecerTexto);
            }
        }

        return dict;
    }

    private (string, string) SplitTitle(string title, int maxLength)
    {
        if (string.IsNullOrEmpty(title))
            return ("", "");

        return title.Length <= maxLength
            ? (title, "")
            : (title.Substring(0, maxLength), title.Substring(maxLength));
    }
}