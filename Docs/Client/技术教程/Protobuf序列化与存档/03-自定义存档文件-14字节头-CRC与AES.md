# 03 · 自定义存档文件：14 字节头、CRC 与 AES

> 本篇范围：一个 `.data` 文件到底长什么样；为什么头是 14 字节、每个字段干什么；CRC 为什么对密文算；加密与损坏状态怎么判定。

---

## 一、What：一个存档文件的完整布局

`SaveFileHeader` 定义 14 字节小端文件头（`SaveModule.FILE_EXT = ".data"`）：

| 偏移 | 大小 | 字段 | 说明 |
|---:|---:|---|---|
| 0 | 4 | magic | 固定 `F U S V`（`{ 'F','U','S','V' }`） |
| 4 | 1 | formatVersion | 当前为 `1`（`CURRENT_FORMAT_VERSION`） |
| 5 | 1 | flags | `bit0 = 1` 表示 AES 加密（`FLAG_ENCRYPTED = 0x01`） |
| 6 | 4 | payloadLength | 实际存储载荷的字节数（**加密后的长度**） |
| 10 | 4 | crc32 | 对实际存储载荷字节计算的 CRC32 |
| 14 | N | payload | protobuf 字节；若加密则为 AES-CBC 密文 |

偏移量在 `SaveFileHeader` 里定义成常量（`OFFSET_FORMAT_VERSION = 4` 等），读写都用常量而不是写死数字。

路径：`Application.persistentDataPath/LocalData/[slotId/]<Key>.data`。

---

## 二、Why：每一项都不能省

### 2.1 magic：一眼认出是不是我们的文件

读取时先比对前 4 字节，不匹配直接判失败。避免把别的文件误当存档解析（也方便系统工具识别）。

### 2.2 formatVersion：为未来格式变更留门

目前只支持版本 1；读到其他版本直接判失败（Corrupt），不做迁移链。版本号放在头里，将来真要换格式（比如压缩标志、不同加密算法），有地方区分。

### 2.3 flags：加密开关放在明文头里

读取方要先知道"这份载荷要不要解密"。所以加密标志放在未加密的头里，读到后根据它决定是否调用 `Utility.Encryption.Aes.AesDecrypt`。

### 2.4 payloadLength：长度自校验

解析时必须满足：

```
m_PayloadLength >= 0 && m_PayloadLength == 文件总字节数 - 14
```

长度对不上（截断、拼接垃圾）直接判失败。在流式/定长解析中，长度是天然的边界。

### 2.5 CRC32：内容完整性校验

CRC 用项目已有的 `Utility.Verifier.GetCrc32(byte[])` 计算（内部每次新建 `Crc32` 实例，线程安全）。

**关键选择：CRC 对"实际存储的载荷字节"计算**。如果启用了 AES，CRC 算的是**密文**而不是明文。原因：

- 读取顺序是"先校验完整性，再解密"——密文先过 CRC，可以在解密前拒掉损坏文件，避免解密异常/浪费；
- 写入时先加密得到 `stored`，再对 `stored` 算 CRC 组头。

### 2.6 AES 加密：可选、由构建期配置注入

密钥不放在 `GameSetting`/场景里，而是构建期注入：在构建基础配置中勾选平台的「是否对本地存档加密」，构建机/CI 设置环境变量 `FU_SAVE_ENCRYPTION_KEY`；`BuildBaseConfig` 只保存**环境变量名**，构建时读取密钥并烘焙进临时生成的 `EnvironmentConfig`（随包，player 构建完成后临时资产会被删除）。

`SaveModule.OnInit` 从烘焙后的 `EnvironmentConfig` 读密钥并传给 `SaveFileStore`：

```csharp
var setting = GameSetting.Instance;
var saveEncryptKey = setting.EnvironmentConfig != null ? setting.EnvironmentConfig.SaveEncryptionKey : string.Empty;
var rootPath = Path.Combine(Application.persistentDataPath, DIR_SAVE);
m_store = new SaveFileStore(rootPath, !string.IsNullOrEmpty(saveEncryptKey), saveEncryptKey);
```

- 加密算法复用 `Utility.Encryption.Aes`（AES-CBC + PKCS7；密钥经 `Rfc2898DeriveBytes` 10000 轮 SHA256 派生，单条缓存加锁保护）；
- 构造时校验：`enableEncrypt = true` 且密钥为空直接抛 `ArgumentException`，避免"以为加密了其实写明文"；
- 读取加密档时只看"密钥是否非空"（不看当前写入开关），方便关闭加密后仍能读旧密文；
- 密钥为空或解错 → `TryReadFile` 返回 false → 走回退/损坏处理，不会崩；
- 编辑器 Play 没有烘焙 `EnvironmentConfig` 时密钥为空 = 不加密；加密逻辑自测可直接给 `SaveFileStore` 传测试密钥；
- 密钥随客户端下发，逆向 APK 仍可能提取，属于**混淆级防护**（防随手改档，不防有心破解）；启用后密钥必须保持稳定，换密钥会导致旧密文无法解密、旧档被判损坏。

---

## 三、How：读写的完整校验顺序

### 3.1 写入（`SaveFileStore.Write`）

```
payload（明文 protobuf 字节）
  │ ① 若 CanEncrypt()：AES 加密 → stored（密文），flags = 0x01
  │    否则 stored = payload，flags = 0
  ▼
② 计算 stored 的 CRC32
  ▼
③ BuildFileBytes：magic + 版本 + flags + stored.Length + crc + stored
  ▼
④ WriteFileAtomic：.tmp → Flush(true) → File.Replace / 降级改名
```

### 3.2 读取（`SaveFileStore.Read` + `TryReadFile`）

```
读主文件字节
 ├─ 长度 < 14 → 失败
 ├─ magic 不匹配 → 失败
 ├─ 解析头部（version / flags / payloadLength / crc）
 ├─ formatVersion != 1 → 失败
 ├─ payloadLength < 0 或 != bytes.Length - 14 → 失败
 ├─ CRC 不匹配 → 失败
 ├─ 标志加密但无密钥可解 → 失败
 └─ AES 解密（失败抛异常 → 失败）
```

主文件失败后：

- 存在 `.bak` 且校验通过 → 返回 `LoadedFromBackup`，并把坏主档隔离为 `.corrupt`；
- 主备都失败 → 两边都隔离，返回 `Corrupt`；
- 主档不存在且无 `.bak` → 返回 `Missing`。

### 3.3 读取结果四态（`ELoadStatus`）

| 状态 | 含义 | 上层怎么处理 |
|---|---|---|
| `Loaded` | 主档成功 | 正常使用 |
| `LoadedFromBackup` | 主档坏，`.bak` 成功 | 正常使用（数据是上一份） |
| `Missing` | 主备都不存在 | 首次初始化默认值 |
| `Corrupt` | 主备均不可用/无法解密 | **禁止用默认值覆盖原档**（Model 置 `m_loadFailed` 跳过回写） |

---

## 四、自测（随学随考）

### 题目

1. 14 字节头里的字段依次是什么？各占几字节？
2. 为什么 CRC 要算在加密后的字节上，而不是明文上？
3. 开启加密但密钥为空时，代码在哪一层拦截？为什么不在写入时静默写明文？
4. 读取时 `formatVersion` 不匹配会怎样？本项目做迁移链吗？
5. `LanguageSave { Language = "" }` 的载荷 0 字节，是合法存档还是损坏？
6. 读到 `Corrupt` 时 Model 为什么不能直接 `SaveSync` 默认值？

### 答案

1. magic（4，`FUSV`）、formatVersion（1）、flags（1，bit0 加密）、payloadLength（4）、crc32（4），共 14 字节；后面是载荷。
2. 读取顺序是"先校验再解密"：CRC 校验密文可以在解密前拒绝坏文件；若对明文算 CRC，就必须先解密才能校验，且密文损坏时解密可能抛异常。
3. `SaveFileStore` 构造函数校验，`enableEncrypt && string.IsNullOrEmpty(encryptKey)` 抛 `ArgumentException`。不静默写明文是为了避免配置错时"以为加密实际没加密"的安全假象。
4. 判为损坏（`TryReadFile` 返回失败），走 `.bak` 回退/隔离；本项目不做迁移链，只保留当前版本 1。
5. 合法。proto3 默认值不编码，空消息合法序列化为 0 字节；读取要求长度与 CRC 匹配即可，`Deserialize` 对空载荷返回新实例。
6. 因为此时内存里是默认值，回写会把磁盘上的原始存档（可能还能人工恢复）覆盖掉；Model 用 `m_loadFailed` 守卫跳过落盘。
