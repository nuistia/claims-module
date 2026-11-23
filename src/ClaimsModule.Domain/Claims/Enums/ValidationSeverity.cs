namespace ClaimsModule.Domain.Claims.Enums;

/// <summary>
/// How serious a validation issue is (spec 5.4). Critical issues block Draft → Open and closing;
/// warnings must be acknowledged before Draft → Open (BR-C-02).
/// </summary>
public enum ValidationSeverity
{
    Warning,
    Critical,
}
