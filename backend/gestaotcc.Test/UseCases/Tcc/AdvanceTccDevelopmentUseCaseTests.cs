using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Entities.Document;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Signature;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.TccAdvisorChange;
using gestaotcc.Domain.Entities.UserTcc;
using gestaotcc.Domain.Enums;
using NSubstitute;

namespace gestaotcc.Test.UseCases.Tcc;

public class AdvanceTccDevelopmentUseCaseTests
{
    private const long TccId = 15;
    private const long AdvisorId = 1;
    private const long StudentId = 2;
    private const long SecondStudentId = 3;

    private readonly ITccGateway _tccGateway = Substitute.For<ITccGateway>();
    private readonly IDocumentTypeGateway _documentTypes = Substitute.For<IDocumentTypeGateway>();
    private readonly AdvanceTccDevelopmentUseCase _useCase;

    public AdvanceTccDevelopmentUseCaseTests()
    {
        _useCase = new AdvanceTccDevelopmentUseCase(_tccGateway, _documentTypes);
    }

    [Theory]
    [InlineData("PENDING_SIGNATURES")]
    [InlineData("PENDING_COORDINATION")]
    public async Task Execute_ShouldWaitForPendingAdvisorChanges(string status)
    {
        var tcc = CreateTcc(out var documentType);
        tcc.AdvisorChanges.Add(new TccAdvisorChangeEntity { Status = status });
        Prepare(tcc, documentType);

        var result = await _useCase.Execute(TccId, AdvisorId);

        Assert.Equal(409, result.ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().TryAdvanceDevelopment(TccId, AdvisorId);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("99")]
    public async Task Execute_ShouldRejectAnUnsupportedSignatureMethod(string method)
    {
        var tcc = CreateTcc(out var documentType);
        documentType.MethodSignature = method;
        Prepare(tcc, documentType);

        var result = await _useCase.Execute(TccId, AdvisorId);

        Assert.Equal(409, result.ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().TryAdvanceDevelopment(TccId, AdvisorId);
    }

    [Fact]
    public async Task Execute_ShouldWaitForEveryStudentOnASharedDocument()
    {
        var tcc = CreateTcc(out var documentType);
        var document = Assert.Single(tcc.Documents);
        document.UserId = null;
        document.Signatures = [new SignatureEntity { UserId = StudentId }];
        Prepare(tcc, documentType);

        var result = await _useCase.Execute(TccId, AdvisorId);

        Assert.Equal(409, result.ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().TryAdvanceDevelopment(TccId, AdvisorId);
    }

    [Fact]
    public async Task Execute_ShouldAdvanceWithOnlyTheAssignedStudentAndAdvisorSignatures()
    {
        var tcc = CreateTcc(out var documentType);
        documentType.MethodSignature = nameof(MethoSignatureType.NOT_ONLY_DOCS);
        documentType.Profiles.Add(new ProfileEntity { Role = "ADVISOR" });
        Assert.Single(tcc.Documents).Signatures.Add(new SignatureEntity { UserId = AdvisorId });
        tcc.AdvisorChanges.Add(new TccAdvisorChangeEntity { Status = "APPROVED" });
        Prepare(tcc, documentType,
            new DocumentTypeEntity { Id = 9, Name = "Anexo IX", SignatureOrder = 3 });
        _tccGateway.TryAdvanceDevelopment(TccId, AdvisorId).Returns(true);

        var result = await _useCase.Execute(TccId, AdvisorId);

        Assert.True(result.IsSuccess);
        await _tccGateway.Received(1).TryAdvanceDevelopment(TccId, AdvisorId);
    }

    [Fact]
    public async Task Execute_ShouldRejectADocumentWithNoEligibleSigners()
    {
        var tcc = CreateTcc(out var documentType);
        documentType.Profiles = [new ProfileEntity { Role = "BANKING" }];
        Prepare(tcc, documentType);

        var result = await _useCase.Execute(TccId, AdvisorId);

        Assert.Equal(409, result.ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().TryAdvanceDevelopment(TccId, AdvisorId);
    }

    private void Prepare(TccEntity tcc, params DocumentTypeEntity[] documentTypes)
    {
        _tccGateway.FindTccWorkflow(TccId, AdvisorId).Returns(tcc);
        _documentTypes.FindAll().Returns(documentTypes.ToList());
    }

    private static TccEntity CreateTcc(out DocumentTypeEntity documentType)
    {
        var student = new ProfileEntity { Role = "STUDENT" };
        documentType = new DocumentTypeEntity
        {
            Id = 7,
            Name = "Acompanhamento",
            SignatureOrder = 3,
            MethodSignature = nameof(MethoSignatureType.ONLY_DOCS),
            Profiles = [student]
        };

        return new TccEntity
        {
            Id = TccId,
            Status = nameof(StatusTccType.IN_PROGRESS),
            Step = nameof(StepTccType.DEVELOPMENT_AND_MONITORING),
            UserTccs =
            [
                new UserTccEntity { UserId = AdvisorId, Profile = new ProfileEntity { Role = "ADVISOR" } },
                new UserTccEntity { UserId = StudentId, Profile = student },
                new UserTccEntity { UserId = SecondStudentId, Profile = student }
            ],
            Documents =
            [
                new DocumentEntity
                {
                    DocumentTypeId = documentType.Id,
                    UserId = StudentId,
                    Signatures = [new SignatureEntity { UserId = StudentId }]
                }
            ]
        };
    }
}
