using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Entities.CampiCourse;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Errors;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace gestaotcc.Infra.Gateways;
public class CourseGateway(AppDbContext context) : ICourseGateway
{
    public async Task<ResultPattern<T>> AtomicCatalogWrite<T>(Func<Task<ResultPattern<T>>> write)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(20261013, 2)");
        var result = await write();
        if (result.IsSuccess) await transaction.CommitAsync();
        return result;
    }

    public async Task<CourseEntity> FindByName(string name)
    {
        var course = await context.Courses
            .FirstOrDefaultAsync(x => x.Name == name);

        if (course is null)
            throw new Exception("Curso não encontrado");

        return course;
    }

    public async Task<CampiCourseEntity> FindByCampiAndCourseId(long campiId, long courseId)
    {
        return (await context.CampiCourses.FirstOrDefaultAsync(cc => cc.CampiId == campiId && cc.CourseId == courseId))!;
    }

    public async Task<List<CampiEntity>> FindAllCampis()
    {
        return await context.Campi
            .Include(c => c.CampiCourses)
                .ThenInclude(cc => cc.Course)
            .ToListAsync();
    }

    public async Task<List<CourseEntity>> FindAllCoursesByCampiCourseId(long campiCourseId)
    {
        var campiCourse = await context.CampiCourses.FirstOrDefaultAsync(cc => cc.Id == campiCourseId);
        
        return await context.Courses
            .Where(c => c.CampiCourses
                .Any(cc => cc.CampiId == campiCourse!.CampiId))
            .ToListAsync();
    }
    public async Task<CampiEntity> FindCampiById(long id)
    {
        var campi = await context.Campi.FirstOrDefaultAsync(c => c.Id == id);
        if (campi is null)
            throw new Exception("Campus não encontrado");
        return campi;
    }

    public Task<CampiEntity?> FindCampiForUpdate(long id) =>
        context.Campi.FirstOrDefaultAsync(campi => campi.Id == id);

    public Task<bool> CampiNameExists(string name, long? exceptId = null) =>
        context.Campi.AnyAsync(campi => campi.Id != exceptId.GetValueOrDefault()
            && campi.Name.Trim().ToUpper() == name.ToUpper());

    public async Task<CampiEntity> InsertCampi(CampiEntity campi)
    {
        await context.Campi.AddAsync(campi);
        await context.SaveChangesAsync();
        return campi;
    }

    public async Task<CampiEntity> UpdateCampi(CampiEntity campi)
    {
        context.Campi.Update(campi);
        await context.SaveChangesAsync();
        return campi;
    }

    public async Task DeleteCampi(long id)
    {
        var campi = await FindCampiById(id);
        context.Campi.Remove(campi);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when
            (exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new RecordHasDependentsException("O campus possui cursos ou usuários vinculados.", exception);
        }
    }

    public async Task<bool> HasCampiDependents(long campiId)
    {
        var hasCourses = await context.CampiCourses.AnyAsync(cc => cc.CampiId == campiId);
        if (hasCourses) return true;

        return await context.Users.AnyAsync(u => u.CampiCourse != null && u.CampiCourse.CampiId == campiId);
    }

    public async Task<CourseEntity> FindCourseById(long id)
    {
        var course = await context.Courses.FirstOrDefaultAsync(c => c.Id == id);
        if (course is null)
            throw new Exception("Curso não encontrado");
        return course;
    }

    public Task<CourseEntity?> FindCourseForUpdate(long id) =>
        context.Courses.FirstOrDefaultAsync(course => course.Id == id);

    public Task<bool> CourseNameExists(string name, long campiId) =>
        context.CampiCourses.AnyAsync(link => link.CampiId == campiId
            && link.Course.Name.Trim().ToUpper() == name.ToUpper());

    public Task<bool> CourseNameExistsForUpdate(string name, long courseId) =>
        context.CampiCourses.AnyAsync(link => link.CourseId != courseId
            && link.Course.Name.Trim().ToUpper() == name.ToUpper()
            && context.CampiCourses.Any(current => current.CourseId == courseId && current.CampiId == link.CampiId));

    public async Task<CourseEntity> InsertCourse(CourseEntity course, long campiId)
    {
        var campiCourse = new CampiCourseEntity { CampiId = campiId, Course = course };
        await context.CampiCourses.AddAsync(campiCourse);
        await context.SaveChangesAsync();
        return course;
    }

    public async Task<CourseEntity> UpdateCourse(CourseEntity course)
    {
        context.Courses.Update(course);
        await context.SaveChangesAsync();
        return course;
    }

    public async Task DeleteCourse(long id)
    {
        var course = await FindCourseById(id);
        var links = await context.CampiCourses.Where(link => link.CourseId == id).ToListAsync();
        context.CampiCourses.RemoveRange(links);
        context.Courses.Remove(course);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when
            (exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new RecordHasDependentsException("O curso possui usuários vinculados.", exception);
        }
    }

    public async Task<bool> HasCourseDependents(long courseId)
    {
        return await context.Users.AnyAsync(u => u.CampiCourse != null && u.CampiCourse.CourseId == courseId);
    }
}
