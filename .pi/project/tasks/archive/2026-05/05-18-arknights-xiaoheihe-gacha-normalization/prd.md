# feat: 支持小黑盒明日方舟寻访记录规范化导入

## Goal

支持导入小黑盒导出的明日方舟寻访记录格式，将其规范化为 Starward 明日方舟 `ArknightsGachaRecord` 模型，并避免与鹰角个人中心/Starward 导出的官方记录导入时产生重复或字段冲突。

同时修复本地便携构建目录复用导致 `StarwardDatabase.db`、`config.ini` 等用户账号数据残留在构建产物中的问题，降低账号数据被误打包或分发的风险。

## Requirements

### 导入入口与来源选择

- 来源选择只应用于明日方舟“从 JSON 导入”；原神、星铁、绝区零保持现有导入流程不变。
- 用户选择 JSON 文件后，必须弹出来源选择弹窗，强制二选一：
  - `Starward / 官方格式`
  - `小黑盒格式`
- 来源选择弹窗第一版使用中文硬编码，保持与现有明日方舟导出模式弹窗一致；用户取消来源选择时静默返回，不显示错误。
- 读取 JSON 顶层结构后可自动预选推荐来源，但最终必须以用户选择为准：
  - `root.list` 是 array → 预选 `Starward / 官方格式`。
  - `root.data` 是 object，或 root/root+info 像时间戳对象 → 预选 `小黑盒格式`。
  - 自动预选优先看结构，不依赖 `export_app`。
- 来源探测只做轻量顶层结构判断：不完整解析记录、不联网刷新 `gacha_table.json`、不做 UID/字段完整校验。
- 用户选错来源时严格报错，不自动 fallback 到另一种来源，也不提供自动转换。
- 来源校验采用“结构必需，metadata 辅助校验”：
  - `export_app` 缺失允许。
  - `export_app` 是当前来源允许。
  - `export_app` 是未知工具名时，只要结构匹配就允许。
  - `export_app` 明确属于另一个已知来源时拒绝。
- 同一 JSON 同时出现 Starward `list` 和小黑盒 `data` 时视为混合结构，拒绝整个导入。
- 不新增导入预览确认；仅保留来源选择和缺 UID 确认。导入后使用现有 Toast 风格显示汇总结果，不新增详情窗口。
- 小黑盒导入不自动生成转换后的 Starward JSON 文件；用户需要标准格式时使用现有导出功能。

### Starward / 官方格式导入规则

- `Starward / 官方格式` 必须是 root object，且 `list` 必须是 array。
- 不再接受 root array 作为明日方舟 Starward / 官方格式。
- `list` 为空是合法空导入：提示没有可导入记录，返回 0，不切换 UID。
- 必需能确定单一 UID：
  - `info.uid` 存在，且所有记录 UID 缺失或与 `info.uid` 一致；或
  - `info.uid` 缺失，但 `list` 内非空 UID 只有一个，用这个唯一 UID 补全缺 UID 记录；或
  - 文件无 UID，且用户确认导入到当前选中 UID。
- 如果 `info.uid` 与记录 UID 冲突，或 `list` 内出现多个不同 UID，拒绝整个导入。
- 文件里有明确单一 UID 时，与当前页面选中 UID 不同也允许导入，导入后沿用现有 Starward 逻辑切换/添加 UID；只有文件缺 UID 时才走当前 UID 确认。
- 每条记录至少必须能确定：`uid`、`charName`、`rarity`、`gachaTs`、`pos`。
- 字段名大小写差异允许：如 `uid`/`Uid`、`charName`/`CharName`、`rarity`/`Rarity`、`gachaTs`/`GachaTs`。
- `pos` 可接受 `pos` / `position` / `Position`，因为它们是同一语义。
- 收紧字段 fallback：不要再把 `name`、`rank_type`、`time` 等宽松旧字段作为 Starward / 官方格式的兼容来源。
- `rarity` 支持 JSON number 整数或整数字符串，范围必须为 `0..5`；不接受 `rank_type` fallback、小数、空值或超范围值。
- `gachaTs` 支持合理范围内的 Unix 毫秒或 Unix 秒：
  - 秒值转换为 `seconds * 1000` 后保存，但只视为秒级兜底时间。
  - 毫秒值保留原值，并具备官方毫秒时间优先级。
  - 不合理范围的 `gachaTs` 属于记录级错误，跳过该条。
- `isNew` 严格解析：只接受 bool、`0/1`、`"0"/"1"`、`"true"/"false"`；其他值保存为 `null`，计入 warning，不跳过记录。
- `Lang` 使用记录内 `lang` 优先，`info.lang` 次之；缺失时留空。国际服/非 zh-cn 规则后续单独设计。

### 小黑盒格式导入规则

- `小黑盒格式` 支持三种结构：
  - `{ "info": { ... }, "data": { "<unix_seconds>": { "p": "<pool>", "c": [...] } } }`
  - `{ "<unix_seconds>": { "p": "<pool>", "c": [...] } }`
  - `{ "info": { ... }, "<unix_seconds>": { "p": "<pool>", "c": [...] } }`
- 不支持 `data` 之外的别名字段，如 `records`、`gacha` 等；小黑盒来源不接受 `list`。
- 如果 root 存在 `data`：
  - `data` 必须是 object。
  - 只读取 `data` 内 timestamp 分组。
  - root 同级不允许再出现 timestamp 分组；混用则拒绝整个导入。
- 如果 root 不存在 `data`：允许读取 root 同级 timestamp 分组，并忽略 `info` metadata。
- `data` 为空或没有合法分组是合法空导入：提示没有可导入记录，返回 0，不切换 UID。
- 时间戳 key 只接受合理范围内的 Unix 秒正整数；不接受毫秒 key，不自动除以 1000。
  - 建议有效范围：`2000-01-01` 到 `2100-01-01`。
  - 单个分组时间戳非法时跳过该分组并汇总；整个文件没有任何合法记录时提示无可导入记录。
- 每个分组必须包含：
  - `p`: 非空卡池名，映射为 `PoolName`。
  - `c`: 干员数组。
- 缺 `p`、`p` 为空、缺 `c`、`c` 不是数组时跳过该分组并汇总提示。
- 不强制 `c` 长度必须是 1 或 10；`c.length == 0` 跳过该分组，`c.length > 10` 仍逐条导入但计入异常长度 warning。
- 每条 `c` 至少包含：
  - `[0]`: `charName`，非空字符串。
  - `[1]`: `rarity`，支持 number 整数或整数字符串，范围 `0..5`，保持鹰角/Starward 0 基稀有度，原样保存，不做 `-1` 转换。
  - `[2]`: `isNew`，可选；严格支持 bool、`0/1`、`"0"/"1"`、`"true"/"false"`。
- 小黑盒 `isNew` 缺失或无法解析时保存为 `null`，计入 warning，不跳过记录。
- 小黑盒记录的 `Position` 使用 `c` 数组下标：十连为 `0..9`，单抽为 `0`，异常长度也按下标保存。
- 如果小黑盒文件缺少 UID，必须沿用当前 UID 确认流程：
  - 当前页面有选中 UID 时，用户确认后导入到该 UID。
  - 没有当前 UID 时显示 warning。
  - 用户取消 UID 确认时静默返回，不导入。
- 小黑盒 `uid` 支持 number 或 string 两种正整数表示；无效 UID 等同于缺 UID。
- 小黑盒 `Lang` 使用 `info.lang`；缺失时默认 `zh-cn`。国际服/非 zh-cn 规则后续单独设计。

### 去重与合并

- 小黑盒记录与官方记录判定为同一条记录的跨来源 identity：
  - 同 UID
  - 同 Unix 秒（`GachaTs / 1000`）
  - 同 `Position`
  - 同 `CharName`
  - 同 `Rarity`
- `Rarity` 不同不视为同一条跨来源记录，不参与秒级/毫秒级合并；若最终撞数据库唯一键，按普通冲突保留旧值并报告。
- 数据库唯一约束保持不变，不新增迁移：`Uid + Position + GachaTs + CharName`。`Rarity` 只用于服务层跨来源匹配和冲突判断。
- 所有秒级兜底记录后续都可被官方毫秒值升级，不限于小黑盒来源：
  - 小黑盒 timestamp key 秒值。
  - Starward / 官方格式中 10 位秒级 `gachaTs` 转换出的 `seconds * 1000`。
- 官方毫秒级 `GachaTs` 优先：
  - 导入秒级记录时，如果数据库已有同 identity 的毫秒记录，incoming 使用已有毫秒 `GachaTs` 合并，不插入秒级重复行。
  - 官方同步/官方格式导入毫秒记录时，如果数据库已有同 identity 的秒级记录，将旧记录升级为官方毫秒 `GachaTs`。
  - 如果升级目标毫秒行已存在，先把秒级行可补字段合并进毫秒行，再删除秒级重复行，避免唯一键冲突。
- 官方来源包括鹰角 Account Center 同步和用户选择 `Starward / 官方格式` 的 JSON 导入；官方同步也必须执行秒级记录升级，避免同步后重复。
- 不做全库自动清理重复记录；只对本次导入/同步 incoming records 触达的 identity 执行合并修复。
- 不新增数据库字段：不添加 `ImportSource`、`CategorySource`、`IsInferredCategory` 等来源列。
- 文件内部重复记录在内存里先合并去重，不拒绝整个文件：
  - 按来源 identity 分组。
  - 空字段可由同组其他记录非空字段补全。
  - 非空字段冲突保留第一条并计入 warning/冲突提示。
- 保持现有保守合并原则：新空值不覆盖旧非空值；非空冲突默认保留旧值并报告。
- `PoolName` 不参与跨来源 identity；合并时旧空新非空则补全，旧非空新空则保留旧值，旧非空新非空且不同则保留旧值并计入冲突。官方 `PoolName` 不自动覆盖旧值。
- 用户选择 `Starward / 官方格式` 且文件明确提供的 `CategoryId` / `CategoryName` 按官方格式字段处理，不依赖 `export_app=Starward`。
- 官方来源可覆盖旧 category，但只在旧值能由当前 `PoolName + GachaTs + gacha_table.json` 规则重新推断出来时允许覆盖；否则按普通冲突处理并保留旧值。
- 用户选择 `小黑盒格式` 时，`CategoryId` / `CategoryName` 来自推断补缺，不具备官方覆盖优先级。

### Category 推断

- 所有明日方舟 JSON 导入来源（`Starward / 官方格式` 与 `小黑盒格式`）都可使用 `ArknightsGameResource` 的 `gamedata/excel/gacha_table.json` / `ArknightsGachaPool` 作为 category 推断主依据。
- 只要存在记录缺失 `CategoryId` 或 `CategoryName`，且记录有 `PoolName + GachaTs`，就可以 best-effort 刷新现有 `ArknightsGachaPool` 缓存；刷新失败不阻断导入，只是不补全 category。
- 只有 `PoolName + GachaTs 秒级时间` 能唯一匹配 `ArknightsGachaPool` 时，才推断 category；否则保持缺失字段为空。
- 推断值只填补缺失字段，不覆盖导入文件中已有的非空 `CategoryId` / `CategoryName`：
  - 两者都缺 → 同时填入推断值。
  - 只缺 `CategoryId` → 只补 `CategoryId`。
  - 只缺 `CategoryName` → 只补 `CategoryName`。
  - 两者都有非空值 → 不主动推断覆盖。
- 如果导入文件里的 `CategoryId` / `CategoryName` 看起来不一致，只警告、不拒绝、不跳过、不用推断值修正，保留文件原值。
- 推断规则：
  - 标准寻访：`NORM` / `SINGLE` / `DOUBLE` 或 `gachaRuleType` 为 `0 / 5 / 9` → `normal` / `标准寻访`。
  - 中坚寻访：`CLASSIC` / `FESCLASSIC` / `CLASSIC_DOUBLE` / `CLASSIC_ATTAIN` 或 `gachaRuleType` 为 `4 / 6 / 7 / 10` → `classic` / `中坚寻访`。
  - 限定寻访：`LIMITED` 或 `gachaRuleType` 为 `1`，按 `openTime` 的 UTC+8 月份推断：
    - 1 月 / 2 月 → `spring_fest` / `限定寻访\n春节`
    - 7 月 / 8 月 / 9 月 → `summer_fest` / `限定寻访\n夏季`
    - 其他 → `anniver_fest` / `限定寻访\n庆典`
  - 特殊寻访：`LINKAGE` / `SPECIAL` / `ATTAIN` / `RETURN` 或 `gachaRuleType` 为 `2 / 3 / 8 / 11` → `special` / `特殊寻访`。

### UID 与错误处理

- 明日方舟普通 JSON 导入路径只支持单 UID 文件。
- 来源结构不匹配、混合 `list` + `data`、`export_app` 明确属于另一已知来源、UID 冲突/多 UID 属于文件级错误，拒绝整个导入。
- 空 `list` / 空 `data` / 无合法分组或记录属于合法空导入：提示没有可导入记录，返回 0，不切换 UID。
- 单条缺少或无效 `charName`、`rarity`、`gachaTs`、`pos` 属于记录级错误，跳过该条并汇总提示。
- 小黑盒单个 timestamp 分组缺 `p`/`c` 或时间戳非法属于分组级错误，跳过该分组并汇总提示；若最终无合法记录则提示无可导入记录。
- 导入结果使用现有 Toast 风格汇总显示；不新增详情窗口。汇总中应包含有值的关键信息，例如来源、解析/导入数量、跳过数量、重复合并、冲突、category 推断数量、官方时间升级数量、category 覆盖数量、warning 原因等。

### 构建产物隐私

- 本地便携构建输出目录不得保留运行时用户数据：`StarwardDatabase.db`、`StarwardDatabase.db-wal`、`StarwardDatabase.db-shm`、`config.ini`、`.cache`、`DatabaseBackup`、`Screenshots` 等。
- `build.ps1` 重新构建 `build/Starward` 等仓库 `build/` 下输出目录时，应在构建前清理上述敏感运行时文件/目录，避免账号数据进入构建产物。
- 清理整个 `.cache` 目录，不单独保留 WebView、日志、缩略图、背景、更新缓存等任何缓存。
- 清理逻辑只删除明确的运行时/隐私数据，不删除整个 `$Output` 目录。
- 清理逻辑必须限制在仓库 `build/` 目录下；当用户传入 `build/` 外 `-Output` 时，只 warning 并跳过清理，避免误删外部路径。
- 本任务只修 `build.ps1` 的本地 `build/` 输出目录隐私清理；暂不修改 `publish.cs` 或新 CI 发布流程。

### 实现与验证边界

- 导入解析使用 `JsonDocument` 手动解析，不新增小黑盒 DTO，不修改 JSON source-generation context。
- 实现时使用内部 enum 表示记录来源/合并来源，不使用散落字符串，不持久化来源。
- 导入解析/规范化逻辑拆到 `ArknightsGachaService.Import.cs` partial 文件；通用 Insert/Merge/SQLite 写入逻辑先保留在 `ArknightsGachaService.cs`。
- 第一版以构建验证和本地手动验证为主，不强制新增测试项目。
- `xunfang_Data/` 只作为本地验证样例，不提交；如后续需要自动测试，应另造假 UID + 最小脱敏 fixture。
- `nul` 文件与本任务无关，暂不处理。
- 实现和验证完成后，再更新相关 Trellis spec，记录小黑盒导入、来源选择、秒/毫秒合并、category 推断等长期约定。

## Acceptance Criteria

- [ ] 明日方舟 JSON 导入在选择文件后弹出来源选择，强制选择 `Starward / 官方格式` 或 `小黑盒格式`，并按顶层结构轻量自动预选推荐项。
- [ ] 来源选择只影响明日方舟导入；其他游戏导入流程保持不变。
- [ ] 选择 `Starward / 官方格式` 时，只接受 root object + `list` array；不接受 root array、小黑盒 `data`、或混合 `list + data` 结构。
- [ ] 选择 `小黑盒格式` 时，支持 `info + data`、裸时间戳对象、`info + root timestamp` 三种结构；不接受 Starward `list`、`records`/`gacha` 等别名、或 `data + root timestamp` 混用结构。
- [ ] `export_app` 缺失或未知时允许结构匹配的导入；明确属于另一已知来源时拒绝。
- [ ] 明日方舟 JSON 导入只支持单 UID；`info.uid` 与记录 UID 冲突或多 UID 拒绝整个导入；`list` 内唯一 UID 可补全缺 UID 记录。
- [ ] 缺 UID 文件必须经用户确认后才能导入到当前选中 UID；无当前 UID 时 warning，用户取消确认时静默返回。
- [ ] 空 `list` / 空 `data` / 无合法记录是合法空导入，提示没有可导入记录且不切换 UID。
- [ ] Starward / 官方格式字段规则收紧：接受大小写差异和 `pos/position/Position`，不再接受 `name`、`rank_type`、`time` fallback。
- [ ] Starward / 官方格式 `gachaTs` 支持合理 Unix 毫秒和 10 位 Unix 秒；秒值转换为 `seconds * 1000` 并作为秒级兜底。
- [ ] 小黑盒记录按时间戳分组和 `c` 数组下标规范化为 `ArknightsGachaRecord`，并正确解析 `PoolName`、`CharName`、`Rarity`、`IsNew`、`Position`、`GachaTs`、`Lang`。
- [ ] 小黑盒 timestamp key 只接受合理 Unix 秒；`c` 长度不强制 1/10；缺 `p/c` 或非法 timestamp 的分组会跳过并汇总提示。
- [ ] 所有明日方舟 JSON 导入的 `rarity` 支持 number 或整数字符串且必须在 `0..5`；`isNew` 严格解析，异常值保存 `null` 并 warning。
- [ ] 所有明日方舟 JSON 导入在缺失 category 字段时，best-effort 使用 `gacha_table.json` / `ArknightsGachaPool` 推断缺失的 `CategoryId` / `CategoryName`；匹配不唯一或缓存不可用时保持空值，不阻断导入。
- [ ] category 推断只补缺失字段，不覆盖导入文件已有非空 category；导入文件内 category id/name 可能不一致时只 warning，不拒绝。
- [ ] 同 UID、同 Unix 秒、同 Position、同 CharName、同 Rarity 的秒级/毫秒级记录不会重复插入。
- [ ] 官方毫秒级 `GachaTs` 优先；官方导入/同步能把已有秒级记录升级为官方毫秒时间；目标毫秒行已存在时会合并后删除秒级重复行。
- [ ] 文件内部重复记录会在内存中合并去重，不拒绝整个文件。
- [ ] 官方来源可以覆盖当前规则可重新推断出的旧 category；其他 category 冲突仍保留旧值并报告。
- [ ] `PoolName` 冲突保守合并：不参与 identity，不由官方来源自动覆盖旧非空值。
- [ ] 不新增明日方舟寻访记录数据库字段，不修改数据库唯一约束，不持久化导入来源。
- [ ] 不做全库自动重复清理，只对本次导入/同步触达的 identity 执行秒级/毫秒级修复。
- [ ] 导入结果使用现有 Toast 风格汇总，不新增预览窗口或详情窗口。
- [ ] `build.ps1` 构建前会清理仓库 `build/` 下输出目录中的敏感运行时文件/目录，且不会清理仓库 `build/` 外路径。
- [ ] 本地便携构建输出目录不包含 `StarwardDatabase.db`、`config.ini`、`.cache`、数据库备份、截图等用户账号/运行时数据。
- [ ] `build.ps1` 验证以 PowerShell 语法解析、`git diff --check` 和静态 review 为主，不做破坏性 build 外路径模拟。
- [ ] 构建通过；至少覆盖 Starward official JSON、小黑盒 `info+data` JSON、小黑盒裸时间戳 JSON、小黑盒 `info+root timestamp` JSON、缺 UID 确认、UID 冲突拒绝、混合结构拒绝、文件内重复、官方/秒级重复合并的手动验证。

## Notes

- Keep `prd.md` focused on requirements, constraints, and acceptance criteria.
- Complex enough to warrant `design.md` and `implement.md` before `task.py start`.
- Existing sample files are under `xunfang_Data/` and are local test data; do not commit user data.
