# pipeline/ — 分子对接计算层

只放「Linux 命令行里跑、产出文件」的东西：准备结构、打分、对接、批量、比对、画图。
**不放** Unity / 头显 / GUI 相关内容（那些在 `../UnityMolVR/`）。

## 两种跑法（同一个 env.yml）

### A. 本机原生（默认，快）
```bash
./setup.sh                    # 一次性，建出 ./_env
./_env/bin/vina --help
./_env/bin/python analyze.py
```
`_env/` 是可丢弃的：坏了删掉重跑 `setup.sh` 即可，不动系统 Python。

### B. 容器（给老师/别人的机器复现，需 docker）
```bash
../../tools/dock/docker.sh build -t handdock/sci:1 .
../../tools/dock/docker.sh run --rm -v "$PWD":/work -w /work handdock/sci:1 python analyze.py
```

## 内容
- `env.yml` — 依赖清单（rdkit / openbabel / meeko / vina / mdanalysis / biopython / numpy…）
- `Dockerfile` — 同清单的镜像
- `setup.sh` — 原生环境一键建立
- `scripts/` — 可复跑脚本（prep / score / dock / compare），**所有报告里的数字都从这里产出**

## 口径约定（重要）
- 打分以「相对差值」比较；我们的 5 项打分与官方 Vina 有约 +2 kcal/mol 的偏移（1HVR/XK2：−23.29 vs −21.22 的分子间项）
- 报告里引用官方数值时写明「Vina 报告值（含扭转/去溶剂化项）」，不要和我们实现的数值混用
