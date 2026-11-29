# decode

Windows 本地 TEA / XTEA / XXTEA、RC4、AES 标准与魔改加解密工具，面向 CTF 与算法学习。

## 功能

- 五种算法的标准参数与可配置魔改规则。
- Hex、Base64、UTF-8、字节转义、整数数组等 20 种输入输出格式。
- Key 变换、明文前处理、密文后处理及配置 JSON 导入和导出。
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
- `SHA256SUMS.txt`：原发布包的文件校验记录。

进入 `source/` 运行 `build.bat`，使用系统 .NET Framework C# 编译器构建。

在项目根目录的命令提示符中运行自检：

```bat
start /wait "" decode.exe --self-test self-test-new.log
```

自检需要 `source/testdata/`。本地测试日志不纳入版本管理。

## 范围

工具处理已知密钥和明确配置的算法变换，不自动破解未知 Key，也不覆盖任意专有算法。
运算完成不等于明文正确，请结合已知向量、文本或文件结构核对。

## 许可证

[MIT License](LICENSE.txt)。
