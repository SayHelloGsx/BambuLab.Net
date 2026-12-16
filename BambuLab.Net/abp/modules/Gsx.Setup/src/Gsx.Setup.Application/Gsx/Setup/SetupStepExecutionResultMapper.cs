using Gsx.Setup.Protocol;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace Gsx.Setup;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupStepExecutionResultMapper : MapperBase<SetupStepExecutionResultModel, SetupStepExecutionResultDto>
{
    public override partial SetupStepExecutionResultDto Map(SetupStepExecutionResultModel source);

    public override partial void Map(SetupStepExecutionResultModel source, SetupStepExecutionResultDto destination);
}
