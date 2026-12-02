namespace BambuLab.Sdk;

public enum GcodeStateEnum
{
    IDLE = 0,
    PREPARE = 1,
    RUNNING = 2,
    PAUSE = 3,
    FINISH = 4,
    FAILED = 5,
    SLICING = 6,
    INIT = 7,
    UNKNOWN = -1
}
