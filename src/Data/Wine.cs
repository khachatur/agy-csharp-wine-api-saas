namespace WineApi.Data;

public class Wine
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Grape { get; set; }
    public string Region { get; set; } = string.Empty;
    public string Variety { get; set; } = string.Empty;
    public double Rating { get; set; }
    public string? Notes { get; set; }
}
