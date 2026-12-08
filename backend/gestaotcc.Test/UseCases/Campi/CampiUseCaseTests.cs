using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases;
using gestaotcc.Domain.Errors;
using gestaotcc.Application.UseCases.Campi;
using gestaotcc.Domain.Dtos.Campi;
using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Entities.CampiCourse;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Exceptions;
using NSubstitute;

namespace gestaotcc.Test.UseCases.Campi;

public class CampiUseCaseTests
{
    private static readonly AuditActor Actor = new("1", "test-request");
    private readonly IAuditLogger _auditLogger = Substitute.For<IAuditLogger>();
    private readonly ICourseGateway _courseGateway = Substitute.For<ICourseGateway>();
    private readonly IAppLoggerGateway<CreateCampiUseCase> _loggerCreate = Substitute.For<IAppLoggerGateway<CreateCampiUseCase>>();
    private readonly IAppLoggerGateway<DeleteCampiUseCase> _loggerDelete = Substitute.For<IAppLoggerGateway<DeleteCampiUseCase>>();
    private readonly IAppLoggerGateway<FindAllCampiUseCase> _loggerFindAll = Substitute.For<IAppLoggerGateway<FindAllCampiUseCase>>();
    private readonly IAppLoggerGateway<UpdateCampiUseCase> _loggerUpdate = Substitute.For<IAppLoggerGateway<UpdateCampiUseCase>>();

    public CampiUseCaseTests()
    {
        _courseGateway.AtomicCatalogWrite(Arg.Any<Func<Task<ResultPattern<CampiEntity>>>>())
            .Returns(call => call.Arg<Func<Task<ResultPattern<CampiEntity>>>>()());
        _courseGateway.AtomicCatalogWrite(Arg.Any<Func<Task<ResultPattern<bool>>>>())
            .Returns(call => call.Arg<Func<Task<ResultPattern<bool>>>>()());
    }

    // ───────────── CreateCampiUseCase ─────────────

    [Fact]
    public async Task CreateCampi_ShouldReturnSuccess_WhenCampiIsCreated()
    {
        var dto = new CreateCampiDTO("Campus Recife", "Recife");
        var created = new CampiEntity(1, dto.Name, dto.City, new List<CampiCourseEntity>());

        _courseGateway.InsertCampi(Arg.Any<CampiEntity>()).Returns(Task.FromResult(created));

        var useCase = new CreateCampiUseCase(_courseGateway, _loggerCreate, _auditLogger);
        var result = await useCase.Execute(dto, Actor);

        Assert.True(result.IsSuccess);
        Assert.Equal("Campus Recife", result.Data?.Name);
        Assert.Equal("Recife", result.Data?.City);
    }

    // ───────────── DeleteCampiUseCase ─────────────

    [Fact]
    public async Task DeleteCampi_ShouldReturnFailure_WhenCampiNotFound()
    {
        _courseGateway.FindCampiForUpdate(99).Returns(Task.FromResult<CampiEntity?>(null));

        var useCase = new DeleteCampiUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(99);

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task DeleteCampi_ShouldReturnSuccess_WhenCampiExists()
    {
        var campi = new CampiEntity(1, "Campus Paulista", "Paulista", new List<CampiCourseEntity>());
        _courseGateway.FindCampiForUpdate(1).Returns(Task.FromResult<CampiEntity?>(campi));
        _courseGateway.DeleteCampi(1).Returns(Task.CompletedTask);

        var useCase = new DeleteCampiUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(1);

        Assert.True(result.IsSuccess);
        Assert.True(result.Data);
        await _courseGateway.Received(1).DeleteCampi(1);
    }

    [Fact]
    public async Task DeleteCampi_ShouldReturn409_WhenCampiHasDependents()
    {
        var campi = new CampiEntity(1, "Campus Paulista", "Paulista", new List<CampiCourseEntity>());
        _courseGateway.FindCampiForUpdate(1).Returns(Task.FromResult<CampiEntity?>(campi));
        _courseGateway.HasCampiDependents(1).Returns(true);

        var useCase = new DeleteCampiUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(1);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
        await _courseGateway.DidNotReceive().DeleteCampi(Arg.Any<long>());
    }

    [Fact]
    public async Task DeleteCampi_ShouldReturn409_WhenDependentAppearsDuringDelete()
    {
        var campi = new CampiEntity(1, "Campus Paulista", "Paulista", new List<CampiCourseEntity>());
        _courseGateway.FindCampiForUpdate(1).Returns(Task.FromResult<CampiEntity?>(campi));
        _courseGateway.DeleteCampi(1).Returns(Task.FromException(
            new RecordHasDependentsException("Curso vinculado")));

        var useCase = new DeleteCampiUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(1);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task DeleteCampi_ShouldPropagateUnexpectedLookupFailure()
    {
        var failure = new InvalidOperationException("Falha no acesso ao catálogo");
        _courseGateway.FindCampiForUpdate(99).Returns(Task.FromException<CampiEntity?>(failure));

        var useCase = new DeleteCampiUseCase(_courseGateway, _loggerDelete);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.Execute(99)));
        await _courseGateway.DidNotReceive().DeleteCampi(Arg.Any<long>());
    }

    // ───────────── FindAllCampiUseCase ─────────────

    [Fact]
    public async Task FindAllCampi_ShouldReturnListOfCampis()
    {
        var course = new CourseEntity(1, "Sistemas de Informação", "TECNOLOGIA");
        var campiCourse = new CampiCourseEntity(1,
            new CampiEntity(1, "Campus Recife", "Recife", new List<CampiCourseEntity>()),
            course, new List<gestaotcc.Domain.Entities.User.UserEntity>(), 1, 1);

        var campis = new List<CampiEntity>
        {
            new CampiEntity { Id = 1, Name = "Campus Recife", City = "Recife",
                CampiCourses = new List<CampiCourseEntity> { campiCourse } }
        };
        _courseGateway.FindAllCampis().Returns(Task.FromResult(campis));

        var useCase = new FindAllCampiUseCase(_courseGateway, _loggerFindAll);
        var result = await useCase.Execute();

        Assert.True(result.IsSuccess);
        Assert.Single(result.Data);
        Assert.Equal("Campus Recife", result.Data[0].Name);
        Assert.Single(result.Data[0].Courses);
        Assert.Equal("Sistemas de Informação", result.Data[0].Courses[0].Name);
    }

    [Fact]
    public async Task FindAllCampi_ShouldReturnEmptyList_WhenNoCampisExist()
    {
        _courseGateway.FindAllCampis().Returns(Task.FromResult(new List<CampiEntity>()));

        var useCase = new FindAllCampiUseCase(_courseGateway, _loggerFindAll);
        var result = await useCase.Execute();

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Data);
    }

    // ───────────── UpdateCampiUseCase ─────────────

    [Fact]
    public async Task UpdateCampi_ShouldReturnFailure_WhenCampiNotFound()
    {
        var dto = new UpdateCampiDTO(99, "Novo Nome", "Nova Cidade");

        var useCase = new UpdateCampiUseCase(_courseGateway, _loggerUpdate, _auditLogger);
        var result = await useCase.Execute(dto, Actor);

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task UpdateCampi_ShouldReturnSuccess_WhenCampiUpdated()
    {
        var campi = new CampiEntity(1, "Campus Antigo", "Cidade Antiga", new List<CampiCourseEntity>());
        var dto = new UpdateCampiDTO(1, "Campus Atualizado", "Cidade Nova");
        var updated = new CampiEntity(1, dto.Name, dto.City, new List<CampiCourseEntity>());

        _courseGateway.FindCampiForUpdate(1).Returns(campi);
        _courseGateway.UpdateCampi(Arg.Any<CampiEntity>()).Returns(Task.FromResult(updated));

        var useCase = new UpdateCampiUseCase(_courseGateway, _loggerUpdate, _auditLogger);
        var result = await useCase.Execute(dto, Actor);

        Assert.True(result.IsSuccess);
        Assert.Equal("Campus Atualizado", result.Data?.Name);
    }
}

