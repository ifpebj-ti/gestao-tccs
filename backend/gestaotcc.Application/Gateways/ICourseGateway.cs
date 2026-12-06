using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Entities.CampiCourse;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.Gateways;
public interface ICourseGateway
{
    Task<ResultPattern<T>> AtomicCatalogWrite<T>(Func<Task<ResultPattern<T>>> write);
    Task<CourseEntity> FindByName(string name);
    Task<CampiCourseEntity> FindByCampiAndCourseId(long campiId, long courseId);
    Task<List<CampiEntity>> FindAllCampis();
    Task<List<CourseEntity>> FindAllCoursesByCampiCourseId(long campiCourseId);
    Task<CampiEntity> FindCampiById(long id);
    Task<CampiEntity?> FindCampiForUpdate(long id);
    Task<bool> CampiNameExists(string name, long? exceptId = null);
    Task<CampiEntity> InsertCampi(CampiEntity campi);
    Task<CampiEntity> UpdateCampi(CampiEntity campi);
    Task DeleteCampi(long id);
    Task<bool> HasCampiDependents(long campiId) => Task.FromResult(false);

    Task<CourseEntity> FindCourseById(long id);
    Task<CourseEntity?> FindCourseForUpdate(long id);
    Task<bool> CourseNameExists(string name, long campiId);
    Task<bool> CourseNameExistsForUpdate(string name, long courseId);
    Task<CourseEntity> InsertCourse(CourseEntity course, long campiId);
    Task<CourseEntity> UpdateCourse(CourseEntity course);
    Task DeleteCourse(long id);
    Task<bool> HasCourseDependents(long courseId) => Task.FromResult(false);
}
