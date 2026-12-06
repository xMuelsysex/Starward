# 修复截图捕获 0x88990003 异常

## Goal

修复游戏截图捕获时 `CanvasBitmap.CreateFromDirect3D11Surface(...)` 抛出 `0x88990003 / D2DERR_UNSUPPORTED_OPERATION` 导致截图失败的问题。

## Requirements

- 截图捕获遇到 Win2D 不支持当前 Direct3D surface 的情况时，不应直接失败。
- 保持现有 HDR 捕获与 SDR 转换逻辑；仅在 HDR/高级色彩 surface 无法转换时降级到 SDR/R8 捕获。
- 设置页“测试截图”路径也应应用同类降级，避免相同异常在测试入口复现。
- 失败仍需记录日志并走现有错误 UI，不新增无提示的静默失败。

## Acceptance Criteria

- [x] `ScreenCaptureService` 在 `0x88990003` 转换失败时重试 `R8G8B8A8UIntNormalized` 捕获并保存截图。
- [x] 设置页测试截图在同类异常下也重试 SDR/R8 捕获。
- [x] 非该错误的异常不被吞掉，仍走现有日志和错误提示。
- [x] `build.ps1` 构建通过。

## Notes

- 用户日志显示异常点：`src/Starward/Features/Screenshot/ScreenCaptureService.cs:line 202`。
- Windows SDK `winerror.h` 记录 `0x88990003` 为 `D2DERR_UNSUPPORTED_OPERATION`。
