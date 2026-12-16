using Gsx.Setup.Protocol;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace Gsx.Setup;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupSchemaSnapshotMapper : MapperBase<SetupSchemaSnapshotModel, SetupSchemaSnapshotDto>
{
    public override partial SetupSchemaSnapshotDto Map(SetupSchemaSnapshotModel source);

    public override partial void Map(SetupSchemaSnapshotModel source, SetupSchemaSnapshotDto destination);
}
