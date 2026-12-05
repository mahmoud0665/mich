using MechanicShop.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MechanicShop.Api.Common;

// One SQL transaction and cross-process lock for schedule writes. Invalid requests
// roll back the request and its notifications together, including intermediate saves.
public sealed class ScheduleWriteMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http, AppDbContext db)
    {
        var path = http.Request.Path;
        bool write = http.Request.Method is "POST" or "PUT" or "DELETE" or "PATCH";
        if (!write || !(path.StartsWithSegments("/api/appointment-requests") || path.StartsWithSegments("/api/work-orders") || path.StartsWithSegments("/api/users") || path.StartsWithSegments("/api/employees"))) { await next(http); return; }
        await using var transaction = await db.Database.BeginTransactionAsync(http.RequestAborted);
        await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result = sp_getapplock @Resource=N'MechanicShop.Schedule', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @result < 0 THROW 51000, 'Schedule busy. Please retry.', 1;", http.RequestAborted);
        var original = http.Response.Body;
        await using var buffer = new MemoryStream(); http.Response.Body = buffer;
        try
        {
            await next(http);
            if (http.Response.StatusCode < 400) await transaction.CommitAsync(http.RequestAborted);
            else await transaction.RollbackAsync(http.RequestAborted);
            buffer.Position = 0; await buffer.CopyToAsync(original, http.RequestAborted);
        }
        finally { http.Response.Body = original; }
    }
}
