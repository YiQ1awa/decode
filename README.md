# decode

Windows 本地 TEA / XTEA / XXTEA、RC4、AES 标准与魔改加解密工具，面向 CTF 与算法学习。

当前版本：**3.1.0**。更新内容见 [CHANGELOG.md](CHANGELOG.md)。

## 功能

- 五种算法的标准参数与可配置魔改规则。
- Hex、Base64、UTF-8、字节转义、整数数组等 20 种输入输出格式。
- Key 变换、明文前处理、密文后处理及配置 JSON 导入和导出。
- 完整任务保存/载入、实际字节及有效参数预览、过期结果提示和取消运算。
- RC4 Key 索引步长、输出索引偏移；Zero 解密可保留末尾零字节。
- 命令行执行完整任务，以及 Python 调用复现脚本导出。
- 随附源码、参考实现、测试向量、魔改练习和界面截图。
- 数据本地处理；界面运行无需 Python、Java 或管理员权限。

## 使用

下载仓库 ZIP 并完整解压，双击 `decode.exe`。

运行环境：Windows 10/11，.NET Framework 4.5 或以上，推荐 4.8。

1. 选择算法和操作，填写 Key、输入数据及必要的 IV。
2. 根据目标代码选择模式、填充、端序及轮数。
3. 魔改参数描述加密端规则，解密由工具自动执行逆处理。
4. 点击“生成结果”，切换显示格式或保存真实字节。

完整说明：[README.txt](README.txt) · [魔改参数说明](魔改参数说明.txt) · [进制速查](进制速查.txt)。

## 截图

![TEA](screenshots/TEA.png)

![RC4 魔改](screenshots/RC4-magic.png)

![AES 魔改](screenshots/AES-magic.png)

## 源码与测试

- `source/`：C# 源码、构建脚本和参考测试实现。
- `source/testdata/`：算法测试向量。
- `examples/`：五种算法的魔改参数及解密练习。
- `screenshots/`：界面截图。
- `SHA256SUMS.txt`：当前发布文件的 SHA-256 校验记录（不包含校验清单自身）。

进入 `source/` 运行 `build.bat`，使用系统 .NET Framework C# 编译器构建。自动化构建可使用 `build.bat --ci`，不会等待按键。仓库包含 Windows 自动构建和自检工作流。

在项目根目录的命令提示符中运行自检：

```bat
start /wait "" decode.exe --self-test self-test-new.log
```

自检需要 `source/testdata/`。本地测试日志不纳入版本管理。

## 完整任务与复现

主界面的“任务 / 参数”菜单可以预览解析后的输入、Key/IV 字节与有效轮数，或保存、载入完整任务 JSON。原来的“魔改 JSON”仅保存魔改规则；完整任务还保存算法、操作、模式、填充、端序、Delta、轮数、Drop-N、输入与输出格式。

完整任务和导出的 Python 脚本**包含 Key 和输入数据**。勿将真实敏感任务上传到公开仓库。

```bat
start /wait "" decode.exe --task task.json result.bin
```

退出码 0 表示运算完成；非 0 表示任务无效或执行失败。结果文件是原始字节，不是 Hex 文本。

导出的 `replay.py` 使用 Python 标准库调用同目录下的 `decode.exe`，也可显式指定路径：

```bat
python replay.py --exe "D:\tools\decode.exe" --out result.bin
```

这是本工具内核的调用复现脚本，并非独立 Python 算法实现。独立参考向量仍由 `source/make_magic_vectors.py` 等脚本生成。

## 输入与结果注意事项

- 分隔的短 Hex 字节按字节处理：`0x1, 0x2` → `01 02`，`0x7, 0x25` → `07 25`。连续 Hex 仍须每字节两位；负 Hex 会报错。
- 修改输入或参数后，旧结果会标为过期，并禁用复制、保存和转输入；重新计算后恢复。
- Zero 去填充会删除原文末尾的零。勾选“解密时保留末尾零字节”可保留完整块，再根据已知原文长度手动截取。
- 点击“取消计算”会请求中止运算；解析和界面格式化阶段不提供逐字节进度。

## 范围

工具处理已知密钥和明确配置的算法变换，不自动破解未知 Key，也不覆盖任意专有算法。
运算完成不等于明文正确，请结合已知向量、文本或文件结构核对。

## 许可证

[MIT License](LICENSE.txt)。
