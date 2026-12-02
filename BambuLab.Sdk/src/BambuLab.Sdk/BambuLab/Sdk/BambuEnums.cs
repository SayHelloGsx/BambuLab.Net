namespace BambuLab.Sdk;

public enum BambuConnectionMode
{
    Lan = 0,
    Cloud = 1,
    Hybrid = 2
}

public enum BambuCloudRegion
{
    Global = 0,
    China = 1
}

public enum FanType
{
    PartCooling = 1,
    Auxiliary = 2,
    Chamber = 3
}

public enum AxisType
{
    X = 0,
    Y = 1,
    Z = 2
}

public enum CameraStreamType
{
    None = 0,
    Port6000Jpeg = 1,
    Rtsps = 2
}
