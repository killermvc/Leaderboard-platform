using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Repositories;

public static class DbUpdateExceptionHelper
{
    public static bool IsUniqueConstraintCollision(DbUpdateException exception, string constraintName)
    {
        string details = exception.ToString();
        if (!details.Contains(constraintName, StringComparison.OrdinalIgnoreCase))
            return false;

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            int? number = GetProviderNumber(current);
            if (number is 1062 || number is 2601 || number is 2627)
                return true;
        }

        return false;
    }

    private static int? GetProviderNumber(Exception exception)
    {
        var numberProperty = exception.GetType().GetProperty("Number");
        if (numberProperty?.GetValue(exception) is int number)
            return number;

        var errorNumberProperty = exception.GetType().GetProperty("ErrorNumber");
        if (errorNumberProperty?.GetValue(exception) is int errorNumber)
            return errorNumber;

        return null;
    }
}
