# 修复截图捕获 0x88990003 异常 - Design

## Boundary

本修复只处理 Win2D 从 `Direct3D11CaptureFrame.Surface` 创建 `CanvasBitmap` 时返回 `D2DERR_UNSUPPORTED_OPERATION` 的兼容性失败。不改变截图入口、保存路径、编码格式或剪裁逻辑。

## Root Cause

用户日志中的 HRESULT `0x88990003` 对应 Windows SDK `D2DERR_UNSUPPORTED_OPERATION`。当前代码在 HDR 显示器上优先用 `R16G16B16A16Float` 创建 frame pool，然后直接调用：

```csharp
CanvasBitmap.CreateFromDirect3D11Surface(CanvasDevice.GetSharedDevice(), frame.Surface, 96)
```

部分驱动/窗口/surface 组合无法被 Win2D 接收，导致截图流程在保存前整体失败。

## Approach

- 保留现有 HDR 优先路径。
- 捕获 `COMException` 且 `HResult == 0x88990003` 时，记录 warning。
- 重新用 `DirectXPixelFormat.R8G8B8A8UIntNormalized` 捕获一帧并走现有 SDR 分支。
- 设置页测试截图也使用同样的降级 helper。
- 其他异常继续抛出，保持现有错误日志和 UI。

## Trade-Off

降级后的截图不保留 HDR 浮点帧信息，但比截图直接失败更符合用户预期。正常 HDR path 成功时仍保持原行为。

