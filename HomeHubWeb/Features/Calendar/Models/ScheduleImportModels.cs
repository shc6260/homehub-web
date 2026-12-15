using System.Text.Json.Serialization;

namespace HomeHubWeb.Features.Calendar.Models;

[JsonConverter(typeof(JsonStringEnumConverter<ExtractionStatus>))]
public enum ExtractionStatus { SUCCESS, PARTIAL, FAILED }

[JsonConverter(typeof(JsonStringEnumConverter<WorkStatus>))]
public enum WorkStatus { WORK, OFF, UNCERTAIN }

[JsonConverter(typeof(JsonStringEnumConverter<ScheduleImportAction>))]
public enum ScheduleImportAction { INSERT, UPDATE, UNCHANGED, DELETE, NONE, SKIP, CONFLICT }

public sealed record ScheduleImage(string Name, string MediaType, byte[] Bytes);

public sealed record ScheduleExtraction(ExtractionStatus Status, string? ErrorCode, string? ErrorMessage,
    string[] Warnings, ExtractedSchedule[] Schedules);

public sealed record ExtractedSchedule(int Month, int Day,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] DayOfWeek DayOfWeek,
    string? StartTime, string? EndTime, string? AttendanceCode, WorkStatus WorkStatus);

public sealed record ImportScheduleDraft(ExtractedSchedule Original, DateOnly? Date,
    string Title, TimeOnly? StartTime, TimeOnly? EndTime, WorkStatus WorkStatus, bool Include);

public sealed record ImportSource(long Id, string Name);

public record ScheduleImportRequest(long EventTypeId, string ImportSourceName, ConfirmedSchedule[] Schedules);

public sealed record ApplyScheduleImportRequest(long EventTypeId, string ImportSourceName,
    ConfirmedSchedule[] Schedules, string PreviewToken) : ScheduleImportRequest(EventTypeId, ImportSourceName, Schedules);

public sealed record ConfirmedSchedule(DateOnly Date, string? Title, string? StartTime, string? EndTime,
    WorkStatus WorkStatus, bool IsExcluded);

public sealed record ImportExistingEvent(string Title, DateOnly StartDate, DateOnly EndDate,
    TimeOnly? StartTime, TimeOnly? EndTime, bool IsAllDay);

public sealed record ScheduleImportRow(DateOnly Date, ImportExistingEvent[] ExistingSchedules,
    ConfirmedSchedule ProposedSchedule, DateOnly? ProposedEndDate, ScheduleImportAction Action);

public sealed record ScheduleImportCounts(int Inserted, int Updated, int Deleted, int Unchanged,
    int Skipped, int Conflicts, int None);

public sealed record ScheduleImportPreview(long? ImportSourceId, string ImportSourceName, bool WillCreateImportSource,
    ScheduleImportRow[] Rows, ScheduleImportCounts Counts, string? PreviewToken);

public sealed record ScheduleImportResult(ImportSource ImportSource, bool CreatedImportSource, ScheduleImportCounts Counts);
