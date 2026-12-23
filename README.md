# 清台研习室 · ClearTableLab

一款用 C# 和 Windows Forms 编写的台球模拟与训练程序。欢迎交流选球、走位、攻防策略和球桌物理。

- 中八和九球人机对战，可选强攻或防守型 AI。
- 四球、六球、九球和中八清台练习。
- 可关闭的母球线路预览与建议走位区。
- 逐杆复盘、同球形 AI 试打、独立重练、错题和能力统计。

## 从源码编译

在安装了 .NET Framework 4.x 的 64 位 Windows 上，打开源码目录，在 PowerShell 运行以下命令。

~~~powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /target:winexe /win32icon:Table.ico /out:ClearTableLab.exe *.cs
~~~

编译完成后运行 ClearTableLab.exe。鼠标拖动瞄准，左右方向键微调，上下方向键调节力度，空格出杆。

## 数据与限制

分享版不含预训练模型、个人存档或历史成绩。运行后会在当前用户的 %LOCALAPPDATA%\ClearTableLab-Share-20261221 目录保存数据，已有同版记录会继续沿用。

中八采用程序内的休闲规则。走位区和点评来自模拟估算，不能直接代表现实比赛水平。

