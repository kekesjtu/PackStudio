"""Build a browsable field and case directory from native sweep inputs."""

from collections import Counter, defaultdict
from pathlib import Path


def write_coverage(root: Path, samples) -> None:
    families = defaultdict(list)
    materials = 0
    for path, point in samples:
        if path.startswith("materials/"):
            materials += 1
        else:
            families[point.template].append((path, point))

    lines = [
        "# PACK 原生样本导航",
        "",
        "选择包型查看各分支的原生字段、采样值和专项案例。"
        "表内统计样本点数，选项含布尔、枚举与代表性材料。",
        "",
        "| 包型 | 基线 | 参数 | 选项 | 预设 | 专项 | 合计 |",
        "| --- | ---: | ---: | ---: | ---: | ---: | ---: |",
    ]
    for family, rows in sorted(families.items()):
        counts = Counter(path.split("/")[2] for path, _ in rows)
        directory = root / "packages" / family
        write_family(directory, family, rows)
        lines.append(
            f"| [{family}](packages/{family}/coverage.md) | {counts['baselines']} | "
            f"{counts['parameters']} | {counts['options']} | {counts['presets']} | "
            f"{counts['cases']} | {len(rows)} |"
        )
    lines.append("")
    if materials:
        lines.append(f"[全量材料](materials/)另计 {materials} 个样本。")
    lines.append(f"本库共 {len(samples)} 个样本。采样规则见[参考库说明](README.md)。")
    (root / "coverage.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


def write_family(directory: Path, family: str, rows) -> None:
    fields = defaultdict(list)
    cases = []
    presets = 0
    for path, point in rows:
        relative = path.split("/", 2)[2]
        category = relative.split("/")[0]
        if category in {"parameters", "options"}:
            target = point.metadata["target"]
            baseline = point.metadata["comparison_baseline"].split("/", 2)[2]
            key = (baseline, target["component"], target["property"], relative.rsplit("/", 1)[0])
            fields[key].append(target)
        elif category == "cases":
            cases.append((relative, point.metadata))
        elif category == "presets":
            presets += 1
    lines = [f"# {family} 原生字段", "", "[返回全库](../../coverage.md) · [基线](baselines/)"]
    if presets:
        lines[-1] += f" · [预设（{presets}）](presets/)"
    lines += [
        "",
        "点击字段查看各取值的输入和原生导出。基线列链接到本组使用的对照样本。",
        "",
        "| 基线 | 组件 | 原生字段 | 基线值 | 采样值 |",
        "| --- | --- | --- | --- | --- |",
    ]
    for (baseline, component, field, folder), targets in sorted(fields.items()):
        target = targets[0]
        unit = target.get("unit") or ""
        values = [t["value"] for t in targets]
        if folder.startswith("parameters/"):
            values.sort(key=float)
        label = baseline.split("/")[-1]
        lines.append(
            f"| [{label}]({baseline}/) | {component} | [{field}]({folder}/) | "
            f"{display(target['baseline'])} {unit} | {', '.join(map(display, values))} |"
        )
    if cases:
        lines += ["", "## 专项案例", "", "| 样本 | 研究目的 | 观察 |", "| --- | --- | --- |"]
        for path, metadata in sorted(cases):
            lines.append(
                f"| [{path.split('/')[-1]}]({path}/case.json) | {metadata['purpose']} | "
                f"{metadata['observation']} |"
            )
    (directory / "coverage.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


def display(value) -> str:
    if isinstance(value, bool):
        return str(value).lower()
    return str(value).replace("|", r"\|") if value != "" else "空值"
