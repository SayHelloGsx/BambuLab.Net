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

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupSchemaSnapshotMapper : MapperBase<SetupSchemaSnapshotModel, SetupSchemaSnapshotDto>
{
    public override partial SetupSchemaSnapshotDto Map(SetupSchemaSnapshotModel source);

    public override partial void Map(SetupSchemaSnapshotModel source, SetupSchemaSnapshotDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupValidationResultMapper : MapperBase<SetupValidationResultModel, SetupValidationResultDto>
{
    public override partial SetupValidationResultDto Map(SetupValidationResultModel source);

    public override partial void Map(SetupValidationResultModel source, SetupValidationResultDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupStepExecutionResultMapper : MapperBase<SetupStepExecutionResultModel, SetupStepExecutionResultDto>
{
    public override partial SetupStepExecutionResultDto Map(SetupStepExecutionResultModel source);

    public override partial void Map(SetupStepExecutionResultModel source, SetupStepExecutionResultDto destination);
}
