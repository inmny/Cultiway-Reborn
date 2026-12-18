# Cultiway 使用的 Friflo.Engine.ECS

这里保留与 [随包 DLL](../../Assemblies/Friflo.Engine.ECS.dll) 对应的扩容版源码、[原许可](LICENSE)和独立的 [.NET Framework 4.8 工程](Friflo.Engine.ECS.csproj)。源码沿用分支中的 `src/ECS` 相对路径，便于后续核对上游修改。`.gitattributes` 保留原始字节，避免检出时改变行尾。

## 重建

在 Cultiway 根目录使用支持 C# 12 的 .NET SDK 运行以下命令。首次构建需要还原 NuGet 依赖和本机缺少的 .NET Framework 4.8 引用程序集。

```sh
dotnet build .AssemblySources/Friflo.Engine.ECS/Friflo.Engine.ECS.csproj -c Release
```

输出位于 `.AssemblySources/Friflo.Engine.ECS/bin/Release/net48/`。原库使用 Debug、C# 12、AnyCPU，程序集版本 `0.0.0.0`。独立工程保留 XML 文档和嵌入源码的便携式 PDB，依赖与原分支相同的 `Friflo.Json.Fliox` 1.0.4 和 `System.Runtime.CompilerServices.Unsafe` 6.1.0。工程只构建游戏所用目标，省去上游的多目标打包和发布设置。

[Cultiway 工程](../../Cultiway.csproj)继续从 `Assemblies` 引用库。构建此处的工程仅生成本地文件。后续发布升级时单独核验 ECS 的 DLL 和 XML，避免把输出目录中的框架依赖一并复制进游戏。与每次发布对应的 PDB 应保留在可追溯的构建归档中。

## 容量与维护

- [类型表](src/ECS/Base/EntitySchema.cs)的组件和标签各支持 1 至 1024 号，0 号仍保留。组件额度含内置类型、索引组件和关系。注册超限会给出数量并停止构造。不同世界共用注册表。
- [类型集合](src/ECS/Utils/BitSet.cs)按值复制，使用固定长度的内联存储。低 256 位直接运算，高位记录首尾有效字。枚举、筛选和修改无需分配额外数组。查询签名、迁移缓存、事件和命令使用足够宽的编号。`EntityEvent.TypeIndex` 由 `byte` 改为 `short`，直接读该字段的已编译扩展需要重新编译。
- [实体节点](src/ECS/Entity/EntityNode.cs)保留两个低位掩码，只有实际持有或被链接到高编号索引、关系时才创建扩展。当前 64 位 .NET 10 上节点从 24 增至 32 字节，类型集合从 32 增至 144 字节，事件保持 8 字节。类型集合主要用于原型、查询、批量变更和事件过滤，每个实体只引用自己的原型。
- 非泛型增删改复用[已登记类型的泛型操作](src/ECS/Base/Types/ComponentType.cs)。跨原型更新时旧值取自迁移前的堆，新值取自迁移后的堆。一个命令缓冲中对同一索引组件的多次写入按最终值更新索引。物件复制及删除同步移除旧索引。
- [独立回归](../../Scripts/FrifloTests/verify.py)用 Python 3 和 .NET 10 在临时目录生成测试类型。运行 `python3 Scripts/FrifloTests/verify.py` 直接验证 `Assemblies` 里的 DLL，覆盖满额、超限、随机位运算、编号相差 256、事件与命令、索引、链接、复制和序列化。随包的三个 Friflo JSON 程序集均使用 1.0.4，避免跨运行时解析不同版本。

## 扩容实测

在同一台机器的独立 WorldBox 副本中使用相同脚本，先预热一轮，再取九轮中位数。旧随包库为 Debug，新随包库为 Release。满额组在启动前临时补入 809 种组件和 1,000 种标签，包含 70 种索引组件和 5 种链接关系。正式组移除全部测试类型后重新启动。

|单轮操作，单位毫秒|旧库 215 种组件|新库 215 种组件|新库 1,024 种组件|
|---|---:|---:|---:|
|泛型增删各一万次|0.3582|0.3534|0.4025|
|包含全部、任一各十万次|0.5136|0.3543|0.4937|
|查询 1,024 个实体并读值，重复一百次|2.4736|2.3116|2.3384|

这些值只描述特定操作在两份交付库中的耗时，含构建配置差异。满额组使用同一批查询对象，注册类型数与每个实体持有的组件数分开。旧库非泛型删除失败，无法作为等量增删的基准。

满额组单独核对了 192、255、256、257、511、512、768、1023 和 1024 号组件共存与移除。正式组和满额组都经技能容器增删词条后保存并重载了 44 个单位。另取 `world-format-1` 副本，用新旧两库分别加载，首次转换的 256 条历史跳过记录逐项一致。各自自然推进 30 个模拟秒后按原版存档资格比对编号，新库保存并读回 36 人，旧库 37 人，两组再次读回均无跳过或丢失编号。

## 原始恢复依据

最初恢复的 228 份源码及工程保存在 Cultiway 提交 `3a8a86a36`。以下记录针对该次恢复。

- 原库 SHA-256 为 `9eba67ddb04dabe1f760dffb70f18bdb6110b4025fff184faebf53458550b536`。Cultiway 提交 `a192044a11e4b3692212d5d55dc85a776359a431` 同时保存了该 DLL 和 `Assemblies/Friflo.Engine.ECS.pdb`。PDB 后来在 `ca6385115` 移出工作树。
- 用 `System.Reflection.Metadata` 读取 DLL 的 CodeView 标识和调试目录时间戳，二者与 PDB 的内容标识一致。解出全部 230 份嵌入文档并逐份核对 PDB 记录的校验值。两份是 MSBuild 生成的程序集和目标框架信息，由新工程重新生成。
- 其余 228 份文件和 `inmny/Friflo.Engine.ECS` 的 `06b5161fe07328aae77510c585501273c38e15cf` 下 `src/ECS` 的 C# 源码逐字节相同。DLL 信息版本记录 `73a3ab7a4882b1e2f6c5761e2906d0a5bd244cec`，仅按此版本检出会漏掉合并内容。
- 对照 `friflo/Friflo.Engine.ECS` 的共同基线 `a2c7cf4261fd76ad50a57607a704bd45b987e32b`，分支有 27 个 C# 文件存在差异，包括 Unity 运行时检测、预定义组件命名空间、实体哈希、按类型操作组件、浅复制、查询与性能记录。

## 原始版本复核范围

恢复时在 Linux 使用 .NET SDK 10.0.405 独立构建。原库与重建库比较了 421 个类型、1,101 个字段、2,664 个方法及其中 2,501 个有实现的方法体。将指令中的元数据引用按名称解析后比较，并对照局部变量和异常处理区，结果一致。XML 按成员名比较，1,126 项内容一致。编译器、源码路径、构建标识和输出顺序存在差异，二进制文件的 SHA-256 不同。另用临时 MSBuild 设置核实 Cultiway 实际引用重建库并编译通过。

独立测试同时加载了游戏的 Unity 引用以启用反射注册，分别在两个进程里测试原库与重建库的按类型增加、读取、设置、枚举、克隆、哈希和删除。以下行为在两版中相同，作为恢复基线保留。

1. 创建实体，增加一个测试组件，将其值改成 10，随后克隆实体。
2. 对原实体调用 `RemoveNonGeneric(typeof(测试组件))`，原实体仍持有该组件，查询返回两个实体。调用泛型 `RemoveComponent<测试组件>()` 后只剩克隆实体符合条件。
3. [RemoveNonGeneric](src/ECS/Entity/Extensions/Remove.cs) 选择了 `GetArchetypeAdd`。模组的[技能容器构建](../../Source/Core/Skills/Utils/SkillContainerBuilder.cs)有一个移除词条的调用点。本次扩容已修正该路径，独立游戏验证了移除 `BurstCount` 后仍保留 `SalvoCount`。
