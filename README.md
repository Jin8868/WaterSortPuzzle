# WaterSortPuzzle

Unity 版本：2022.3.17f1c1。使用 Unity Hub 打开本仓库中的 UnityProj。

## 本地依赖

将 AlloyFramework 仓库放在 WaterSortPuzzle 的同级目录。首次检出或同步框架版本后，Windows 运行 `setup.bat`，macOS/Linux 运行 `bash setup.sh`。脚本从框架当前提交生成本项目使用的本地 UPM 包，排除 Wwise 适配器。

已有框架检出时，也可以离线运行 `Tools/Framework/PrepareFrameworkPackage.ps1` 或 `bash Tools/Framework/PrepareFrameworkPackage.sh` 刷新本地包。生成目录是 `LocalPackages/com.alloy.framework`。

## 游戏音频

BGM、倒水和倒计时使用 Unity AudioSource，经框架 AudioManager 播放。音频源文件在 `UnityProj/Assets/Res/Audio/WaterSort`，由 YooAsset 的 DefaultPackage 收集。原音频制作工程保存在 `WwiseProj`，不参与 Unity 构建。

## Git 提交范围

提交业务代码、资源及 .meta、Packages、ProjectSettings，以及配置生成所需的 DesignData 和 Tools。
不提交 Unity 缓存或模板的历史提交。
模板远程保留为 upstream，仅供参考；本项目使用独立的初始提交，不直接合并模板历史。
