namespace ArgonCalculator.Models;

public sealed class CalculationHistoryItem
{
    public string Expression { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string Timestamp { get; set; } = string.Empty;
}
