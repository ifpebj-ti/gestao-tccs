using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.AccessCode;
using gestaotcc.Application.UseCases.Auth;
using gestaotcc.Application.UseCases.Campi;
using gestaotcc.Application.UseCases.Home;
using gestaotcc.Application.UseCases.Profile;
using gestaotcc.Application.UseCases.Signature;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Application.UseCases.User;
using gestaotcc.Domain.Dtos.Home;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Infra.Gateways;
using Microsoft.Extensions.DependencyInjection;
using gestaotcc.Application.UseCases;

namespace gestaotcc.WebApi.Config;

public static class IocDependencyExtensions
{
    public static void AddIocDependencies(this IServiceCollection services)
    {
        // Services
        services.AddScoped<IEmailSender, EmailSender>();
        services.AddScoped<IHtmlTemplateEngine, FakeHtmlTemplateEngine>();
        services.AddScoped<IAuditLogger, PostgresAuditLogger>();

        // Gateways
        services.AddScoped<IEmailGateway, EmailGateway>();
        services.AddScoped<ICourseGateway, CourseGateway>();
        services.AddScoped<IProfileGateway, ProfileGateway>();
        services.AddScoped<IUserGateway, UserGateway>();
        services.AddScoped<IBcryptGateway, BcryptGateway>();
        services.AddScoped<ITokenGateway, TokenGateway>();
        services.AddScoped<ITccGateway, TccGateway>();
        services.AddScoped<IProposalGateway, ProposalGateway>();
        services.AddScoped<ProposalParticipantsUseCase>();
        services.AddScoped<IStorageGateway, StorageGateway>();
        services.AddScoped<IITextGateway, ITextGateway>();
        services.AddScoped(typeof(IAppLoggerGateway<>), typeof(AppLoggerGateway<>));

        // AccessCode
        services.AddScoped<CreateAccessCodeUseCase>();
        services.AddScoped<VerifyAccessCodeUseCase>();
        services.AddScoped<ResendAccessCodeUseCase>();

        // Auth
        services.AddScoped<LoginUseCase>();
        services.AddScoped<BankingLoginUseCase>();
        services.AddScoped<UpdatePasswordUseCase>();
        services.AddScoped<NewPasswordUseCase>();
        services.AddScoped<GoogleAccountEligibilityUseCase>();
        services.AddScoped<GoogleLoginUseCase>();

        // User
        services.AddScoped<CreateUserUseCase>();
        services.AddScoped<FindUserByEmailUseCase>();
        services.AddScoped<FindUserByIdUseCase>();
        services.AddScoped<FindAllUserByFilterUseCase>();
        services.AddScoped<AutoRegisterUseCase>();
        services.AddScoped<RegistrationProof>();
        services.AddScoped<OfficialDocumentSigning>();
        services.AddScoped<UpdateUserUseCase>();
        services.AddScoped<FindAllUserUseCase>();
        services.AddScoped<MyProfileUseCase>();
        services.AddScoped<TccFilesUseCase>();
        services.AddScoped<ChangeOwnPasswordUseCase>();
        services.AddScoped<FindAvailableAdvisorsUseCase>();
        
        // Tcc
        services.AddScoped<CreateTccUseCase>();
        services.AddScoped<ResendInvitationTccEmailUseCase>();
        services.AddScoped<SendStudentVerificationCodeUseCase>();
        services.AddScoped<VerifyCodeInviteTccUseCase>();
        services.AddScoped<FindAllTccByFilterUseCase>();
        services.AddScoped<FindTccWorkflowUseCase>();
        services.AddScoped<AdvanceTccDevelopmentUseCase>();
        services.AddScoped<RequestCancellationTccUseCase>();
        services.AddScoped<ApproveCancellationTccUseCase>();
        services.AddScoped<RequestAdvisorChangeUseCase>();
        services.AddScoped<RequestAdvisorDepartureUseCase>();
        services.AddScoped<FindPendingAdvisorChangeUseCase>();
        services.AddScoped<LinkBankingUserUseCase>();
        services.AddScoped<FindTccCancellationUseCase>();
        services.AddScoped<CreateScheduleTccUseCase>();
        services.AddScoped<EditScheduleTccUseCase>();
        services.AddScoped<SendScheduleEmailUseCase>();
        services.AddScoped<FindTccUseCase>();
        services.AddScoped<TccAccessUseCase>();
        services.AddScoped<ResendInvitationCodeTccUseCase>();
        services.AddScoped<UpdateTccUseCase>();
        services.AddScoped<ConcludePresentationUseCase>();
        services.AddScoped<EvaluateTccUseCase>();
        services.AddScoped<FindPendingInternalBankingEvaluationsUseCase>();
        services.AddScoped<SaveScheduleInfoUseCase>();
        services.AddScoped<UploadTccFileUseCase>();
        services.AddScoped<SubmitTccProposalUseCase>();
        services.AddScoped<ApproveTccProposalUseCase>();
        services.AddScoped<RejectTccProposalUseCase>();
        services.AddScoped<ReformulateTccProposalUseCase>();
        services.AddScoped<CancelTccProposalUseCase>();
        services.AddScoped<UploadFinalTccFileUseCase>();
        services.AddScoped<ConfirmHardCoverUseCase>();
        services.AddScoped<DownloadFinalTccFileUseCase>();
        services.AddScoped<FindCoordinationPendingUseCase>();
        services.AddScoped<ApproveAdvisorChangeUseCase>();
        services.AddScoped<RejectAdvisorChangeUseCase>();
        services.AddScoped<ForwardToLibraryUseCase>();
        services.AddScoped<ConfirmLibraryReceiptUseCase>();
        services.AddScoped<FindLibraryPendingUseCase>();

        // Profile
        services.AddScoped<FindAllProfilesUseCase>();
        
        //Documents Type
        services.AddScoped<IDocumentTypeGateway, DocumentTypeGateway>();
        
        // Signature
        services.AddScoped<SendPendingSignatureUseCase>();
        services.AddScoped<FindAllPendingSignaturesUseCase>();
        services.AddScoped<SignSignatureUseCase>();
        services.AddScoped<DownloadDocumentUseCase>();
        services.AddScoped<FindDocumentUseCase>();
        services.AddScoped<AllDownloadDocumentsUseCase>();
        services.AddScoped<RemoveFilledPdfsUseCase>();
        
        // Home
        services.AddScoped<GetInfoHomeUseCase>();
        
        // Course
        services.AddScoped<FindAllCampiUseCase>();
        services.AddScoped<FindAllCourseByCampiCourseIdUseCase>();
        services.AddScoped<CreateCampiUseCase>();
        services.AddScoped<UpdateCampiUseCase>();
        services.AddScoped<DeleteCampiUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Course.CreateCourseUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Course.UpdateCourseUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Course.DeleteCourseUseCase>();
        
        // Semester
        services.AddScoped<ISemesterGateway, SemesterGateway>();
        services.AddScoped<gestaotcc.Application.UseCases.Semester.CreateSemesterUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Semester.UpdateSemesterUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Semester.DeleteSemesterUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Semester.FindAllSemestersUseCase>();
        services.AddScoped<gestaotcc.Application.UseCases.Semester.FindActiveSemestersUseCase>();
    }
}
