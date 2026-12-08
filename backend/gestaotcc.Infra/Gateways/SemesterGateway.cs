using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Entities.Semester;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore;

namespace gestaotcc.Infra.Gateways;

public class SemesterGateway(AppDbContext context) : ISemesterGateway
{
    public async Task<List<SemesterEntity>> FindAll()
    {
        return await context.Semesters.OrderByDescending(s => s.StartDate).ToListAsync();
    }

    public async Task<List<SemesterEntity>> FindActive()
    {
        return await context.Semesters.Where(s => s.IsActive).OrderByDescending(s => s.StartDate).ToListAsync();
    }

    public async Task<SemesterEntity?> FindById(long id)
    {
        return await context.Semesters.FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<SemesterEntity> Insert(SemesterEntity semester)
    {
        context.Semesters.Add(semester);
        await context.SaveChangesAsync();
        return semester;
    }

    public async Task<SemesterEntity> Update(SemesterEntity semester)
    {
        context.Semesters.Update(semester);
        await context.SaveChangesAsync();
        return semester;
    }

    public async Task Delete(long id)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var semester = await context.Semesters
            .FromSqlInterpolated($"SELECT * FROM \"Semesters\" WHERE \"Id\" = {id} FOR UPDATE")
            .SingleOrDefaultAsync();
        if (semester is null)
        {
            await transaction.CommitAsync();
            return;
        }

        if (await HasDependents(id))
            throw new RecordHasDependentsException("O semestre possui TCCs vinculados.");

        context.Semesters.Remove(semester);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<bool> HasDependents(long semesterId)
    {
        return await context.Tccs.AnyAsync(t => t.SemesterId == semesterId);
    }
}
