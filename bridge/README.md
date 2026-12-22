# CoreCLR bridge 落点

`manifest.coreclr.json` 中的 `bridge` 指向 `bridge/oreo_coreclr_bridge.dll`，路径相对仓库根目录下的 manifest。

该原生 DLL 来自 Oreo C# 扩展层现有的 CoreCLR bridge 发行物，本目录只预留部署位置；DLL 已在 `.gitignore` 中忽略，不由 Mars 重新实现。待 SDK 包/发行物可用后，由打包或部署步骤把它放到这里，当前骨架不包含二进制。
