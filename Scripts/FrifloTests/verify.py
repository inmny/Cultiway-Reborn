"""在临时目录内生成足量的测试类型，验证随包 ECS，不向游戏注册测试组件。"""
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET


HERE = Path(__file__).resolve().parent


def fixture(path: Path) -> None:
    """八种内置组件和一种内置标签也占编号。把待测类型安排在边界上。"""
    types = ["using Friflo.Engine.ECS;"]
    calls = []
    for index in range(2, 71):
        types.append(f"public struct Score{index} : IIndexedComponent<int> {{ "
                     "public int Value; public int GetIndexedValue() => Value; }")
        calls.append(f"aot.RegisterIndexedComponentStruct<Score{index}, int>();")
    calls.append("aot.RegisterLinkRelation<Edge>();")
    # 1 个内置索引、69 个数值索引、1 个关系和 7 个普通内置组件共占 78 位。
    for index in range(79, 1025):
        types.append(f"public struct Marker{index} : IComponent {{ public int Value; }}")
        calls.append(f"aot.RegisterComponent<Marker{index}>();")
    for index in range(2, 1025):
        types.append(f"public struct Label{index} : ITag {{ }}")
        calls.append(f"aot.RegisterTag<Label{index}>();")
    for index in range(1, 258):
        types.append(f"public class Action{index} : Script {{ }}")
        calls.append(f"aot.RegisterScript<Action{index}>();")
    types.append("public static class Fixture { public static void Fill(NativeAOT aot) {")
    path.write_text("\n".join(types + calls + ["} }"]), encoding="utf-8")


def verify() -> None:
    """每个进程独立创建一次全局类型表。"""
    with TemporaryDirectory(prefix="cultiway-friflo-") as directory:
        work = Path(directory)
        project = ET.fromstring('''<Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
          <ItemGroup />
        </Project>''')
        for dll in sorted((HERE.parents[1] / "Assemblies").glob("Friflo.*.dll")):
            ref = ET.SubElement(project.find("ItemGroup"), "Reference", Include=dll.stem)
            ET.SubElement(ref, "HintPath").text = str(dll)
        ET.ElementTree(project).write(work / "Probe.csproj", encoding="utf-8")
        fixture(work / "Fixture.cs")
        (work / "Program.cs").write_bytes((HERE / "Program.test").read_bytes())
        subprocess.run(["dotnet", "build", "-c", "Release", "-v:q"], cwd=work, check=True)
        for mode in ("components", "tags", "full"):
            subprocess.run(["dotnet", "bin/Release/net10.0/Probe.dll", mode], cwd=work, check=True)


if __name__ == "__main__":
    verify()
