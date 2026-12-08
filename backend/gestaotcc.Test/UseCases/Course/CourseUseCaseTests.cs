using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases;
using gestaotcc.Domain.Errors;
using gestaotcc.Application.UseCases.Course;
using gestaotcc.Domain.Dtos.Course;
using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Exceptions;
using NSubstitute;

namespace gestaotcc.Test.UseCases.Course;

public class CourseUseCaseTests
{
    private static readonly AuditActor Actor = new("1", "test-request");
    private readonly IAuditLogger _auditLogger = Substitute.For<IAuditLogger>();
    private readonly ICourseGateway _courseGateway = Substitute.For<ICourseGateway>();
    private readonly IAppLoggerGateway<CreateCourseUseCase> _loggerCreate = Substitute.For<IAppLoggerGateway<CreateCourseUseCase>>();
    private readonly IAppLoggerGateway<DeleteCourseUseCase> _loggerDelete = Substitute.For<IAppLoggerGateway<DeleteCourseUseCase>>();
    private readonly IAppLoggerGateway<UpdateCourseUseCase> _loggerUpdate = Substitute.For<IAppLoggerGateway<UpdateCourseUseCase>>();

    public CourseUseCaseTests()
    {
        _courseGateway.AtomicCatalogWrite(Arg.Any<Func<Task<ResultPattern<CourseEntity>>>>())
            .Returns(call => call.Arg<Func<Task<ResultPattern<CourseEntity>>>>()());
        _courseGateway.AtomicCatalogWrite(Arg.Any<Func<Task<ResultPattern<bool>>>>())
            .Returns(call => call.Arg<Func<Task<ResultPattern<bool>>>>()());
    }

    // ───────────── CreateCourseUseCase ─────────────

    [Fact]
    public async Task CreateCourse_ShouldReturnSuccess_WhenCourseIsCreated()
    {
        var dto = new CreateCourseDTO("Sistemas de Informação", "TECNOLOGIA", 1);
        var created = new CourseEntity(1, dto.Name, dto.Level);

        _courseGateway.FindCampiForUpdate(dto.CampiId).Returns(new CampiEntity());
        _courseGateway.InsertCourse(Arg.Any<CourseEntity>(), dto.CampiId)
            .Returns(Task.FromResult(created));

        var useCase = new CreateCourseUseCase(_courseGateway, _loggerCreate, _auditLogger);
        var result = await useCase.Execute(dto, Actor);

        Assert.True(result.IsSuccess);
        Assert.Equal("Sistemas de Informação", result.Data?.Name);
        Assert.Equal("TECNOLOGIA", result.Data?.Level);
    }

    // ───────────── DeleteCourseUseCase ─────────────

    [Fact]
    public async Task DeleteCourse_ShouldReturnFailure_WhenCourseNotFound()
    {
        _courseGateway.FindCourseForUpdate(99).Returns(Task.FromResult<CourseEntity?>(null));

        var useCase = new DeleteCourseUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(99);

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task DeleteCourse_ShouldReturnSuccess_WhenCourseExists()
    {
        var course = new CourseEntity(1, "Engenharia", "BACHARELADO");
        _courseGateway.FindCourseForUpdate(1).Returns(Task.FromResult<CourseEntity?>(course));
        _courseGateway.DeleteCourse(1).Returns(Task.CompletedTask);

        var useCase = new DeleteCourseUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(1);

        Assert.True(result.IsSuccess);
        Assert.True(result.Data);
        await _courseGateway.Received(1).DeleteCourse(1);
    }

    [Fact]
    public async Task DeleteCourse_ShouldReturn409_WhenCourseHasDependents()
    {
        var course = new CourseEntity(1, "Engenharia", "BACHARELADO");
        _courseGateway.FindCourseForUpdate(1).Returns(Task.FromResult<CourseEntity?>(course));
        _courseGateway.HasCourseDependents(1).Returns(true);

        var useCase = new DeleteCourseUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(1);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
        await _courseGateway.DidNotReceive().DeleteCourse(Arg.Any<long>());
    }

    [Fact]
    public async Task DeleteCourse_ShouldReturn409_WhenDependentAppearsDuringDelete()
    {
        var course = new CourseEntity(1, "Engenharia", "Superior");
        _courseGateway.FindCourseForUpdate(1).Returns(Task.FromResult<CourseEntity?>(course));
        _courseGateway.DeleteCourse(1).Returns(Task.FromException(
            new RecordHasDependentsException("Usuário vinculado")));

        var useCase = new DeleteCourseUseCase(_courseGateway, _loggerDelete);
        var result = await useCase.Execute(1);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task DeleteCourse_ShouldPropagateUnexpectedLookupFailure()
    {
        var failure = new InvalidOperationException("Falha no acesso ao catálogo");
        _courseGateway.FindCourseForUpdate(99).Returns(Task.FromException<CourseEntity?>(failure));

        var useCase = new DeleteCourseUseCase(_courseGateway, _loggerDelete);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.Execute(99)));
        await _courseGateway.DidNotReceive().DeleteCourse(Arg.Any<long>());
    }

    // ───────────── UpdateCourseUseCase ─────────────

    [Fact]
    public async Task UpdateCourse_ShouldReturnFailure_WhenCourseNotFound()
    {
        var dto = new UpdateCourseDTO(99, "Novo Nome", "BACHARELADO");

        var useCase = new UpdateCourseUseCase(_courseGateway, _loggerUpdate, _auditLogger);
        var result = await useCase.Execute(dto, Actor);

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task UpdateCourse_ShouldReturnSuccess_WhenCourseUpdated()
    {
        var course = new CourseEntity(1, "Curso Antigo", "TECNOLOGIA");
        var dto = new UpdateCourseDTO(1, "Curso Atualizado", "BACHARELADO");
        var updated = new CourseEntity(1, dto.Name, dto.Level);

        _courseGateway.FindCourseForUpdate(1).Returns(course);
        _courseGateway.UpdateCourse(Arg.Any<CourseEntity>()).Returns(Task.FromResult(updated));

        var useCase = new UpdateCourseUseCase(_courseGateway, _loggerUpdate, _auditLogger);
        var result = await useCase.Execute(dto, Actor);

        Assert.True(result.IsSuccess);
        Assert.Equal("Curso Atualizado", result.Data?.Name);
        Assert.Equal("BACHARELADO", result.Data?.Level);
    }
}

