namespace InventoryStore.Application.DTOs;

public record JobReusableDto(string ItemName, IReadOnlyList<JobCheckoutDto> Checkouts)
{
    public int TimesCheckedOut => Checkouts.Count;
    public TimeSpan TotalTimeOut => new(Checkouts.Sum(c => c.Duration.Ticks));
    public int UnitsLost => Checkouts.Where(c => c.Standing == "Lost").Sum(c => c.Quantity);
}
