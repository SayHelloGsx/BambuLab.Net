# BambuLab.Net

基于 .NET 构建的拓竹（Bambu Lab）3D 打印机 SDK 与 ABP Framework 10.6 标准业务模块。部分协议与状态模型参考并对齐最新 [greghesp/ha-bambulab](https://github.com/greghesp/ha-bambulab)（`pybambu`）。

## 仓库结构

### 1. `BambuLab.Sdk` (`BambuLab.Sdk/BambuLab.Sdk.sln`)
极简依赖的纯 .NET 打印机通信 SDK，支持多目标框架 `net8.0;net10.0`，仅依赖 `MQTTnet` (5.x) 与 `FluentFTP`，可被任意控制台、桌面、移动或服务端 .NET 项目直接引用：
- **云端认证与查询 (`BambuLab.Sdk.Http`)**：支持中国区与国际区、账号密码登录（自动处理邮箱验证码与 TOTP 两步验证挑战）、邮箱验证码免密登录、直接导入 `AccessToken`（兼容微信/Google/Apple 第三方登录账号）、`u_{uid}` 解析、绑定设备列表与打印任务查询。
- **三种连接模式 (`BambuPrinterClient`)**：`Lan`（纯局域网开发者模式）、`Cloud`（纯云端 MQTT）、`Hybrid`（云端 MQTT + 局域网 FTPS/相机）。
- **MQTT 增量状态引擎 (`BambuLab.Sdk.Mqtt`)**：TLS 8883 通信、断线指数退避重连、防 `pushall` 风暴节流保护、增量 `JsonElement` 合并生成不可变快照 `PrinterStateSnapshot`（涵盖温度、四路风扇、70+ 打印阶段、AMS / 外挂料盘、HMS 健康故障码及固件控制授权状态）。
- **异步 FTPS 与 `.3mf` 解析 (`BambuLab.Sdk.Ftp` / `Packaging`)**：Port 990 隐式 FTPS 目录浏览/上传/下载/删除，以及零额外依赖的 `.3mf` 盘缩略图与切片元数据提取。
- **双模腔体相机 (`BambuLab.Sdk.Camera`)**：内置 P1/A1 系列 6000 端口 TLS 二进制认证与实时 JPEG 帧流抓取（`CaptureSnapshotAsync` / `ReadFramesAsync`），以及 X1/H2D 系列 322 端口 RTSPS 流描述。

### 2. `Gsx.BambuLabPrinter` (`BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln`)
基于 **`.NET 10` + `ABP 10.6.0` + `Volo.Abp.Mapperly` + `PostgreSQL`** 的标准分层模块：
- **领域与持久化 (`Domain.Shared` / `Domain` / `EntityFrameworkCore`)**：支持多租户 `IMultiTenant`、乐观并发令牌 `ConcurrencyStamp`、凭据全链路加密落库（`IStringEncryptionService`）以及用户归属隔离 + `ManageAll` 管理权限穿透。
- **混合连接池与事件总线 (`Application`)**：`PrinterSessionManager` 支持设备级 `AutoConnect` 后台常驻守护与按需空闲超时释放，自动刷新分布式遥测缓存并发布 `PrinterStatusChangedEto`、`PrintJobFinishedEto`、`PrinterHmsFaultEto` 分布式事件。
- **HTTP REST API 与完整 MVC 控制台 (`HttpApi` / `Web` / `Web.Unified`)**：提供拓竹云账号三合一绑定页、3D 打印机机群管理页及单机实时监控与操作工作台（温度/风速/四档调速/跳过零件/AMS 可视化/6000 相机快照/SD 卡 FTPS 直通切片管理）。

## 构建与测试

```powershell
# 构建并运行 BambuLab.Sdk 单元测试
dotnet test BambuLab.Sdk/BambuLab.Sdk.sln

# 构建并运行 ABP 模块与集成测试
dotnet build BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/test/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests.csproj
```
