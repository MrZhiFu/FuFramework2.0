"""为研发客户端和后台构建计算相同的读表代码指纹。"""
import hashlib
from pathlib import Path

GENERATED = Path("Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate")


def signature(directory):
    files = sorted(directory.rglob("*.cs"))
    if not files or not (directory / "TableManager.cs").is_file():
        raise ValueError("缺少生成的读表代码")
    digest = hashlib.sha256()
    for path in files:
        digest.update(path.relative_to(directory).as_posix().encode() + b"\0")
        digest.update(path.read_text(encoding="utf-8-sig").encode() + b"\0")
    return digest.hexdigest()


if __name__ == "__main__":
    directory = Path(__file__).resolve().parents[1] / GENERATED
    path = directory.parent / "Extension/ClientSchema.cs"
    code = '''// 由 Config/client_schema.py 生成，随客户端读表代码更新。
namespace Hotfix.Game.Config
{
	/// <summary>研发客户端只接收匹配当前读表代码的数据。</summary>
	internal static class ClientSchema
	{
		/// <summary>换行符规范化后的代码摘要。</summary>
		internal const string HASH = "%s";
	}
}
''' % signature(directory)
    if not path.exists() or path.read_text(encoding="utf8") != code:
        path.write_text(code, encoding="utf8", newline="\n")
