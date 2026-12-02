---
paths:
  - "{**/*.ps1,**/*.sh,**/*.bat}"
---

# 脚本与编码陷阱

本节三条都是**实际踩过并造成破坏**的坑。

## 1. Write 工具产出的 .ps1 无 BOM

PowerShell 5.1 在中文 Windows 上按 **ANSI** 读取无 BOM 脚本 → 中文字面量乱码破串。

- **对策**：脚本内字面量**一律纯 ASCII**。
- 需要中文输出时，用 `-Encoding utf8` 显式写出，或把中文交给调用方。

## 2. `-replace` 大小写不敏感

`-replace` 默认大小写不敏感，批量改名会**吞掉仅大小写不同的类型名**。

- **对策**：批量改名用 **`-creplace`**，改完立即编译验证。
- 同理适用于任何按正则做的批量文本替换。

## 3. Edit 工具的空白转换危险

历史事故：把 `new_string` 传成空串，删光了整个文件的缩进（两次）。

- **对策**：Tab/空格互转、批量缩进调整**一律用脚本做**（PowerShell/perl），做完 diff 验证。
- 不要用 Edit 工具做整块空白调整。
- 记住本项目缩进是 **Tab**，且 `.editorconfig` 固化 `insert_final_newline = true`——文件末尾**保留**换行；Rider 删末尾换行产生的 diff 不要反向"修复"。

## 4. 中文脚本的编码验证

写含中文的脚本后，跑一次看输出是否乱码；Grep/Read 看到的正常不代表 shell 执行时正常。

## 5. `.bat` 必须保持纯 ASCII

`cmd.exe` 按系统 ANSI 代码页（中文 Windows 为 **936/GBK**）解析 `.bat`，写入非 ASCII（如中文注释）会导致字节错位、**命令解析失败**。

- **对策**：修改 `.bat` 时（如 `Protobuf/*.bat`、`Config/*.bat`）一律纯 ASCII；需要中文说明写到对应 README 里。
- 同类陷阱：`.ps1` 无 BOM 时 PS 5.1 也按 ANSI 读（见第 1 条），两者根源相同——**脚本文件的字面量与执行时编码必须显式受控**。

## 6. 含不可见/特殊 Unicode 字符的替换

C# 字符常量里的 U+0085(NEL)/U+2028(LS)/U+2029(PS) **必须写 `\uXXXX` 转义**——字面形式触发 CS1010"Newline in constant"（编译器把 Unicode 换行字符的字面量视为真实换行）。

- **Edit 工具对含不可见字符行的替换不可靠**（old_string/new_string 不可见且不可比对）。
- **PowerShell `-replace` 会把 `\u` 正则转义解析成实际字符**，也不能用。
- **对策**：用 PowerShell 字符拼接构造（`[string][char]92` 作反斜杠，逐段 `+` 拼接），落盘后逐码点验证（`ToCharArray() | % { [int]$_ }`）。

## 7. bash 双引号内嵌 python 的反斜杠折叠

Bash 工具内联字符串会把 `\\` 折叠成 `\`——钩子脚本里 python 代码包在 bash 双引号内时，python 侧的 `'\\'` 到手已是 `'\'`，SyntaxError 且被 `2>/dev/null` 吞掉，静默失效。

- **对策**：反斜杠归一化移到 bash 层（`FILE="${FILE//\\//}"`），python 只做 JSON 解析。
- **测试数据必须用 Write 工具落盘**，不要靠命令行内联传递。
- Git Bash 的 `/tmp` 与 Windows python 的 `/tmp` **不是同一目录**——跨两者传文件路径要显式用 Windows 路径。
