using System.Collections.Generic;

namespace BambuLab.Sdk;

public class AMS
{
    public int Id { get; }
    public Dictionary<int, FilamentTray> FilamentTrays { get; }
    public string Humidity { get; }
    public int? HumidityRawPercent { get; }
    public float Temperature { get; }
    public int RemainingDryingMinutes { get; }

    public AMS(int id, string humidity, float temperature, int? humidityRawPercent = null, int remainingDryingMinutes = 0)
    {
        Id = id;
        FilamentTrays = new Dictionary<int, FilamentTray>();
        Humidity = humidity ?? string.Empty;
        HumidityRawPercent = humidityRawPercent;
        Temperature = temperature;
        RemainingDryingMinutes = remainingDryingMinutes;
    }

    public AMS(string humidity, float temperature)
        : this(0, humidity, temperature)
    {
    }

    public void SetFilamentTray(FilamentTray filamentTray, int trayIndex)
    {
        FilamentTrays[trayIndex] = filamentTray;
    }

    public FilamentTray? GetFilamentTray(int trayIndex)
    {
        return FilamentTrays.TryGetValue(trayIndex, out var filamentTray) ? filamentTray : null;
    }
}
