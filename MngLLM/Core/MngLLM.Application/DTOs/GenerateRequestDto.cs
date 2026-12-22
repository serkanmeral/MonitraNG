namespace MngLLM.Application.DTOs;

public sealed class GenerateRequestDto
{
    public string? Prompt { get; set; }
    public string? Model { get; set; }
    public bool JsonMode { get; set; } = true;
}

public sealed class GenerateResponseDto
{
    public string Text { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
}
