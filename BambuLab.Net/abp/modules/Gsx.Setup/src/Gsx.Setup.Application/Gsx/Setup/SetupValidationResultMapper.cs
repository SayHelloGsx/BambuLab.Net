using Gsx.Setup.Protocol;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace Gsx.Setup;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SetupValidationResultMapper : MapperBase<SetupValidationResultModel, SetupValidationResultDto>
{
    public override partial SetupValidationResultDto Map(SetupValidationResultModel source);

    public override partial void Map(SetupValidationResultModel source, SetupValidationResultDto destination);
}
