# Cultiway 使用的 Friflo.Engine.ECS

这里保留与 [随包 DLL](../../Assemblies/Friflo.Engine.ECS.dll) 对应的 228 份 C# 源文件、[原许可](LICENSE)和独立的 [.NET Framework 4.8 工程](Friflo.Engine.ECS.csproj)。源码沿用分支中的 `src/ECS` 相对路径，便于后续核对上游修改。`.gitattributes` 保留原始字节，避免检出时改变行尾。

## 重建

在 Cultiway 根目录使用支持 C# 12 的 .NET SDK 运行以下命令。首次构建需要还原 NuGet 依赖和本机缺少的 .NET Framework 4.8 引用程序集。

```sh
dotnet build .AssemblySources/Friflo.Engine.ECS/Friflo.Engine.ECS.csproj -c Debug
```

输出位于 `.AssemblySources/Friflo.Engine.ECS/bin/Debug/net48/`。原库使用 Debug、C# 12、AnyCPU，程序集版本 `0.0.0.0`。独立工程保留 XML 文档和嵌入源码的便携式 PDB，依赖与原分支相同的 `Friflo.Json.Fliox` 1.0.4 和 `System.Runtime.CompilerServices.Unsafe` 6.1.0。工程只构建游戏所用目标，省去上游的多目标打包和发布设置。

[Cultiway 工程](../../Cultiway.csproj)继续从 `Assemblies` 引用库。构建此处的工程仅生成本地文件。后续发布升级时单独核验 ECS 的 DLL 和 XML，避免把输出目录中的框架依赖一并复制进游戏。与每次发布对应的 PDB 应保留在可追溯的构建归档中。

## 恢复依据

- 原库 SHA-256 为 `9eba67ddb04dabe1f760dffb70f18bdb6110b4025fff184faebf53458550b536`。Cultiway 提交 `a192044a11e4b3692212d5d55dc85a776359a431` 同时保存了该 DLL 和 `Assemblies/Friflo.Engine.ECS.pdb`。PDB 后来在 `ca6385115` 移出工作树。
- 用 `System.Reflection.Metadata` 读取 DLL 的 CodeView 标识和调试目录时间戳，二者与 PDB 的内容标识一致。解出全部 230 份嵌入文档并逐份核对 PDB 记录的校验值。两份是 MSBuild 生成的程序集和目标框架信息，由新工程重新生成。
- 其余 228 份文件和 `inmny/Friflo.Engine.ECS` 的 `06b5161fe07328aae77510c585501273c38e15cf` 下 `src/ECS` 的 C# 源码逐字节相同。DLL 信息版本记录 `73a3ab7a4882b1e2f6c5761e2906d0a5bd244cec`，仅按此版本检出会漏掉合并内容。
- 对照 `friflo/Friflo.Engine.ECS` 的共同基线 `a2c7cf4261fd76ad50a57607a704bd45b987e32b`，分支有 27 个 C# 文件存在差异，包括 Unity 运行时检测、预定义组件命名空间、实体哈希、按类型操作组件、浅复制、查询与性能记录。

## 复核范围

恢复时在 Linux 使用 .NET SDK 10.0.405 独立构建。原库与重建库比较了 421 个类型、1,101 个字段、2,664 个方法及其中 2,501 个有实现的方法体。将指令中的元数据引用按名称解析后比较，并对照局部变量和异常处理区，结果一致。XML 按成员名比较，1,126 项内容一致。编译器、源码路径、构建标识和输出顺序存在差异，二进制文件的 SHA-256 不同。另用临时 MSBuild 设置核实 Cultiway 实际引用重建库并编译通过。

独立测试同时加载了游戏的 Unity 引用以启用反射注册，分别在两个进程里测试原库与重建库的按类型增加、读取、设置、枚举、克隆、哈希和删除。以下行为在两版中相同，作为恢复基线保留。

1. 创建实体，增加一个测试组件，将其值改成 10，随后克隆实体。
2. 对原实体调用 `RemoveNonGeneric(typeof(测试组件))`，原实体仍持有该组件，查询返回两个实体。调用泛型 `RemoveComponent<测试组件>()` 后只剩克隆实体符合条件。
3. [RemoveNonGeneric](src/ECS/Entity/Extensions/Remove.cs) 选择了 `GetArchetypeAdd`。模组的[技能容器构建](../../Source/Core/Skills/Utils/SkillContainerBuilder.cs)有一个移除词条的调用点。具体玩法影响需单独实机验证。
