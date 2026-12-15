namespace Lighter.Models;

public sealed class LanPairedDevice
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public LanPairedDevice Clone() => new()
    {
        Id = Id,
        Name = Name,
        TokenHash = TokenHash,
        CreatedUtc = CreatedUtc
    };
}
