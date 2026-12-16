using Gsx.Setup.Protocol;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace Gsx.Setup;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupRuntimeStatusMapper : MapperBase<SetupRuntimeStatusModel, SetupRuntimeStatusDto>
{
    public override partial SetupRuntimeStatusDto Map(SetupRuntimeStatusModel source);

    public override partial void Map(SetupRuntimeStatusModel source, SetupRuntimeStatusDto destination);
}
