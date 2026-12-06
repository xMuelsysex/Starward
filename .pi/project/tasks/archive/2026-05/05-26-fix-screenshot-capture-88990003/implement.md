# 修复截图捕获 0x88990003 异常 - Implementation

## Checklist

1. 在 `ScreenCaptureService` 增加 `D2DERR_UNSUPPORTED_OPERATION` 判断 helper。
2. 在游戏截图路径中，HDR/高级色彩帧转换失败时重试 SDR/R8 捕获。
3. 在设置页测试截图路径中应用同样 fallback。
4. 构建验证：
   - `./build.ps1`
5. 检查 git diff，确认没有纳入无关脏改。

## Risk

- 不应吞掉其他 COMException。
- 不应影响 R8 SDR 正常截图。
- HDR 成功路径不能被无条件降级。
