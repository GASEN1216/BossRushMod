"""BrcmTextureUploadGuard：.brcm 模型的贴图按指针从文件缓冲直接喂给 Unity，这条路不认数组边界，靠下面几条保证不越界读。

背景（2026-12-24 内存审计 MEM02 与当天自审）：解码不再把贴图字节另拷一份，DecodedModel 只记贴图块在文件缓冲里的偏移和长度，
Upload 钉住缓冲后调 LoadRawTextureData(IntPtr, int)。指针重载读多少字节全凭传进去的数：偏移加长度超出缓冲，
就是原生层越界读，不是托管异常。

不变式：
1. DecodedModel 只在 CollectibleShowcaseModels.Decode 里构造；TextureSource / TextureOffset / TextureLength 只在那一个初始化器里赋值。
2. Decode 核对贴图块长度等于按尺寸、级数、格式算出的字节数，并且正好占到文件末尾，核对时的偏移和长度原样记进模型；不再另拷贴图字节。
3. Upload 第一件事是核对贴图块整个落在缓冲里，对不上抛 InvalidDataException；之后才建网格和贴图、钉住缓冲。
   钉住的就是核对过的那块缓冲，句柄在 finally 里释放。
4. 整个编译清单里 LoadRawTextureData 只有这一处；CollectibleShowcaseModels 里钉内存也只有这一次。
5. 交给 Decode / Parse 的缓冲都是当场 File.ReadAllBytes 读出来的新数组：要么直接写在实参里，要么读完紧接着（中间只许隔一句
   「取消了就返回」）交给 Decode，之后同一个代码块里不再碰它。这样除了解码结果没有别人拿着缓冲，上传前不会被改写或复用。
   以后要复用读文件的缓冲，先把「上传完才归还」的次序定下来，再改这一条。
6. 上传完内存里不留第二份：网格 UploadMeshData(!readable)，贴图最后一句 Apply(false, true)。改掉任意一个，
   每个模型都会在内存里多留一份，读数不会报错，只会慢慢变大。
7. DecodedModel 拿着整份文件的字节，不许常驻：没有静态字段装它；实例字段限于 HOLDERS，须在交接或取消时释放。
   要新加一处，先写清楚谁在什么时候放手，再加进 HOLDERS。

文本守卫证明不了引擎拷了多少字节、像素对不对，那只有实机能证（L3：和另拷一份再上传的贴图逐字节比）。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))

from compile_list import parse_compile_sources  # noqa: E402
from cs_source_util import clean_source  # noqa: E402

MODELS = "Integration/Collectibles/CollectibleShowcaseModels.cs"
SCENERY = "Integration/BeastHollow/BeastHollowScenery.cs"

UPLOAD = "internal static void Upload(DecodedModel model, string name, out Mesh mesh, out Texture2D texture, bool readable = false, bool tangents = false)"
DECODE = "internal static DecodedModel Decode(byte[] data)"
PARSE = "internal static bool Parse(byte[] data, string name, out Mesh mesh, out Texture2D texture, bool readable = false)"

TAKE = "byte[]source=model.TextureSource;"
BOUNDS = (TAKE
          + "if(source==null||model.TextureOffset<0||model.TextureLength<=0||model.TextureOffset>source.Length-model.TextureLength)"
          + "thrownewInvalidDataException(")
SIZE_CHECK = "if(textureBytes!=BlockBytes(width,height,mipCount,format==1?8:16)||stream.Length-stream.Position!=textureBytes)returnnull;"
RECORD = "textureOffset=(int)stream.Position;textureLength=textureBytes;"
INITIALIZER = "TextureSource=data,TextureOffset=textureOffset,TextureLength=textureLength"
PIN = "GCHandle.Alloc(source,System.Runtime.InteropServices.GCHandleType.Pinned);"
FEED = "try{texture.LoadRawTextureData(IntPtr.Add(pinned.AddrOfPinnedObject(),model.TextureOffset),model.TextureLength);}finally{pinned.Free();}"

RAW_UPLOAD = re.compile(r"\bLoadRawTextureData\s*\(")
PIN_CALLS = (
    (re.compile(r"\bGCHandle\s*\.\s*Alloc\s*\("), "GCHandle.Alloc"),
    (re.compile(r"\bAddrOfPinnedObject\s*\("), "AddrOfPinnedObject"),
)
# 分配数组（new DecodedModel[n]）不算构造
CONSTRUCT = re.compile(r"\bnew\s+(?:CollectibleShowcaseModels\s*\.\s*)?DecodedModel\b(?!\s*\[)")
FIELD_WRITE = re.compile(r"\bTexture(?:Source|Offset|Length)\s*=(?!=)")
# 读完紧接着解码：byte[] x = File.ReadAllBytes(...); [if (Cancelled) return null;] var m = CollectibleShowcaseModels.Decode(x);
READ_THEN_DECODE = re.compile(
    r"byte\s*\[\s*\]\s*(?P<buffer>\w+)\s*=\s*File\s*\.\s*ReadAllBytes\s*\([^;]*\)\s*;\s*"
    r"(?:if\s*\(\s*Cancelled\s*\)\s*return\s+null\s*;\s*)?"
    r"(?:var|CollectibleShowcaseModels\s*\.\s*DecodedModel)\s+\w+\s*=\s*CollectibleShowcaseModels\s*\.\s*Decode\s*\(\s*(?P=buffer)\s*\)\s*;")
OUTSIDE_USE = re.compile(r"\bCollectibleShowcaseModels\s*\.\s*(?:Decode|Parse)\b(?P<call>\s*\(\s*(?P<fresh>File\s*\.\s*ReadAllBytes\s*\()?)?")
# 拿着解码结果的字段 -> 谁放手。地景块：Take 取走就清格子，最多提前四份；展品：任务对象建完就从 pending 里摘掉。
HOLDERS = {
    "Integration/BeastHollow/BeastHollowScenery.cs": 1,
    "Integration/BeastHollow/BeastHollowExhibits.cs": 1,
    # 金鸟预检后仅本关持有一份。BindGuide 通过 TakeGuide 取走即清空，未进鸟房或取消由 Dispose 清空。
    "Myriad/MyriadKits.cs": 1,
}
STATIC_HOLD = re.compile(r"\bstatic\b[^;=(){}]*\bDecodedModel\b[^;=(){}]*[;=]")
FIELD_HOLD = re.compile(r"\b(?:private|internal|public|protected|readonly)\b[^;=(){}]*\bDecodedModel\b[^;=(){}]*[;=]")
TOKENS = ("DecodedModel", "LoadRawTextureData", "TextureSource", "TextureOffset", "TextureLength", "CollectibleShowcaseModels")


def compact(text):
    return re.sub(r"\s+", "", text)


def rest_of_block(text, start):
    """从 start 到所在代码块收尾的那段文本。"""
    depth = 0
    for i in range(start, len(text)):
        if text[i] == "{":
            depth += 1
        elif text[i] == "}":
            if depth == 0:
                return text[start:i]
            depth -= 1
    return text[start:]


def validate(root=ROOT):
    errors = []
    models_path = root / MODELS
    if not models_path.exists():
        return [MODELS + ": 文件不在"]
    models = clean_source(models_path.read_text(encoding="utf-8-sig"))

    def body(signature):
        if models.count(signature) != 1:
            errors.append(MODELS + ": 方法签名不唯一或缺失 " + signature)
            return ""
        start = models.index("{", models.index(signature)) + 1
        depth, end = 1, start
        while depth and end < len(models):
            depth += {"{": 1, "}": -1}.get(models[end], 0)
            end += 1
        return compact(models[start:end - 1])

    # ---------- 2：解码核对长度，记下的偏移和长度原样进模型 ----------
    decode = body(DECODE)
    if decode:
        if any(decode.count(token) != 1 for token in (SIZE_CHECK, RECORD, INITIALIZER)):
            errors.append(MODELS + ": Decode 必须核对贴图块长度并正好占到文件末尾，再把核对时的偏移和长度原样记进 DecodedModel")
        if "ReadBytes(" in decode:
            errors.append(MODELS + ": Decode 不再把贴图字节另拷一份（ReadBytes），只记位置")

    # ---------- 3：上传先核对范围，再建对象、再钉住 ----------
    upload = body(UPLOAD)
    if upload:
        if not upload.startswith(BOUNDS):
            errors.append(MODELS + ": Upload 第一件事必须是核对贴图块整个落在缓冲里（空缓冲、偏移、长度），对不上抛 InvalidDataException")
        for token in ("newMesh(", "newTexture2D(", PIN, FEED):
            if upload.count(token) != 1:
                errors.append(MODELS + ": Upload 里应当恰好有一处 " + token)
        if upload.count(PIN) == 1 and upload.count(FEED) == 1 and not upload.index(PIN) < upload.index(FEED):
            errors.append(MODELS + ": Upload 要先钉住缓冲再喂贴图")
        after_take = upload[len(TAKE):] if upload.startswith(TAKE) else upload
        if re.search(r"model\.Texture(?:Source|Offset|Length)=(?!=)", upload) or re.search(r"(?<![\w.])source=(?!=)", after_take):
            errors.append(MODELS + ": Upload 核对之后不得再改贴图位置或换缓冲")
        if upload.count("mesh.UploadMeshData(") != 1 or upload.count("mesh.UploadMeshData(!readable);") != 1:
            errors.append(MODELS + ": Upload 要按 mesh.UploadMeshData(!readable) 放掉网格的内存副本")
        if upload.count("texture.Apply(") != 1 or not upload.endswith("texture.Apply(false,true);"):
            errors.append(MODELS + ": Upload 最后一句必须是 texture.Apply(false, true)，把贴图的内存副本交出去")
    if FIELD_HOLD.search(models) or STATIC_HOLD.search(models):
        errors.append(MODELS + ": 解码结果拿着整份文件的字节，不许用字段留着")

    # ---------- 5（本文件）：Parse 把收到的缓冲原样交给 Decode，单件读取当场 ReadAllBytes ----------
    parse = body(PARSE)
    if parse and "DecodedModelmodel=Decode(data);" not in parse:
        errors.append(MODELS + ": Parse 只能把收到的缓冲原样交给 Decode")
    # 不带限定名的调用只会出现在本文件：一处是 Parse 的声明，其余都必须当场读文件；int.Parse 之类带点的不算
    own_parse = len(re.findall(r"(?<![\w.])Parse\s*\(", models))
    own_fresh = len(re.findall(r"(?<![\w.])Parse\s*\(\s*File\s*\.\s*ReadAllBytes\s*\(", models))
    if own_fresh < 1 or own_parse - 1 != own_fresh:
        errors.append(MODELS + ": 本文件调 Parse 必须当场 File.ReadAllBytes，不传别处拿着的缓冲")
    if len(re.findall(r"(?<![\w.])Decode\b", models)) != 2:
        errors.append(MODELS + ": 本文件里 Decode 只有声明和 Parse 里那一次调用")

    # ---------- 1、4（本文件）：各只有一处 ----------
    for pattern, name in PIN_CALLS + ((RAW_UPLOAD, "LoadRawTextureData"),):
        hits = len(pattern.findall(models))
        if hits != 1:
            errors.append(MODELS + ": " + name + " 应当恰好出现一次（Upload 里），现在 " + str(hits) + " 次")
    hits = len(CONSTRUCT.findall(models))
    if hits != 1:
        errors.append(MODELS + ": DecodedModel 只在 Decode 里构造一次，现在 " + str(hits) + " 次")
    hits = len(FIELD_WRITE.findall(models))
    if hits != 3:
        errors.append(MODELS + ": TextureSource / TextureOffset / TextureLength 只在 Decode 的初始化器里各赋值一次，现在共 " + str(hits) + " 次")

    # ---------- 1、4、5：编译清单里的其他文件 ----------
    bat = (root / "compile_official.bat").read_text(encoding="utf-8", errors="replace")
    for path in parse_compile_sources(bat):
        file = root / path
        if path == MODELS or not file.exists():
            continue
        text = file.read_text(encoding="utf-8-sig", errors="replace")
        if not any(token in text for token in TOKENS):
            continue
        cleaned = clean_source(text)
        if RAW_UPLOAD.search(cleaned):
            errors.append(path + ": LoadRawTextureData 只能出现在 " + MODELS + " 的 Upload 里；别处要喂原始贴图数据，先改 BrcmTextureUploadGuard")
        if CONSTRUCT.search(cleaned):
            errors.append(path + ": DecodedModel 只能由 CollectibleShowcaseModels.Decode 构造（那里核对过贴图块的位置）")
        if STATIC_HOLD.search(cleaned):
            errors.append(path + ": 不许用静态字段留着 DecodedModel，它拿着整份文件的字节")
        holds = len(FIELD_HOLD.findall(cleaned))
        if holds != HOLDERS.get(path, 0):
            errors.append(path + ": 拿着 DecodedModel 的字段应当有 " + str(HOLDERS.get(path, 0)) + " 处，现在 " + str(holds) + " 处；新加的先写清谁放手，再改 HOLDERS")
        if path == "Myriad/MyriadKits.cs":
            body = compact(cleaned)
            if "vardata=guide;guide=null;returndata;" not in body or "publicvoidDispose(){guide=null;" not in body:
                errors.append(path + ": 取走金鸟模型、未取即退场时都必须清掉预检数据")
        if path == SCENERY and "made[taken++]=null;" not in compact(cleaned):
            errors.append(path + ": 地景块取走以后要当场清掉格子（made[taken++] = null）")
        if FIELD_WRITE.search(cleaned):
            errors.append(path + ": 不得改写 DecodedModel 的 TextureSource / TextureOffset / TextureLength")
        for match in READ_THEN_DECODE.finditer(cleaned):
            if re.search(r"\b" + re.escape(match.group("buffer")) + r"\b", rest_of_block(cleaned, match.end())):
                errors.append(path + ": 缓冲 " + match.group("buffer") + " 交给 Decode 之后不能再碰（上传时还要从它里面读贴图）")
        for use in OUTSIDE_USE.finditer(READ_THEN_DECODE.sub("", cleaned)):
            if use.group("call") is None:
                errors.append(path + ": CollectibleShowcaseModels.Decode / Parse 只能直接调用，不当委托传来传去（守卫要看得见交进去的缓冲）")
            elif use.group("fresh") is None:
                errors.append(path + ": 交给 CollectibleShowcaseModels.Decode / Parse 的缓冲必须是当场 File.ReadAllBytes 读出来的新数组")
    return errors


def main():
    errors = validate()
    if errors:
        print("BrcmTextureUploadGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("BrcmTextureUploadGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
