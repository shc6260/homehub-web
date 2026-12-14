using System.ComponentModel.DataAnnotations;

namespace HomeHubWeb.Features.Calendar.Models;

public sealed record EventTypeModel(long Id, string Name, string? Color, bool IsSystem);

public sealed class EventTypeInput
{
    [Required(ErrorMessage = "일정 유형 이름을 입력하세요.")]
    [StringLength(100, ErrorMessage = "일정 유형 이름은 100자 이하여야 합니다.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "일정 유형 색상은 20자 이하여야 합니다.")]
    public string? Color { get; set; }
}
