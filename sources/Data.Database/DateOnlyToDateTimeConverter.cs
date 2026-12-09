using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Data.Database
{
    /// <summary>Speichert <see cref="DateOnly"/> als DateTime (Mitternacht) – Workaround für MySql.EntityFrameworkCore.</summary>
    public sealed class DateOnlyToDateTimeConverter : ValueConverter<DateOnly, DateTime>
    {
        public DateOnlyToDateTimeConverter()
            : base(
                d => d.ToDateTime(TimeOnly.MinValue),
                d => DateOnly.FromDateTime(d))
        {
        }
    }
}
