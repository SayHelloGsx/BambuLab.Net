namespace BambuLab.Sdk;

/// <summary>
/// Bambu Lab printer speed levels matching MQTT 'print_speed' / 'spd_lvl' values ("1".."4").
/// </summary>
public enum PrintSpeedEnum
{
    Silent = 1,
    Standard = 2,
    Sport = 3,
    Ludicrous = 4
}
