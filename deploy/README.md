# Buffer C 部署包

## 系统要求

- Ubuntu 22.04 / 24.04 / 26.04 (x64)
- 4GB RAM+
- 端口 5000 (SECS-II HSMS)、5001 (Web UI) 可用

## 快速部署

```bash
# 1. 拷贝 deploy/ 目录到服务器
scp -r deploy/ user@server:/tmp/buffer-c/

# 2. SSH 到服务器，安装
ssh user@server
cd /tmp/buffer-c
sudo bash install.sh

# 3. 检查状态
sudo systemctl status buffer-c
sudo journalctl -u buffer-c -f
```

## 文件结构

```
/opt/b16bufferc/
├── B16BufferC.App           ← 主程序 (自包含，无需 .NET Runtime)
├── *.dll                    ← 依赖库
├── appsettings.json         ← 配置文件 (修改 PLC IP 后重启)
└── data/
    └── buffer-c.db          ← SQLite 数据库 (自动创建)
```

## 配置修改

编辑 `/opt/b16bufferc/appsettings.json`，修改 PLC 的 IP 地址为实际值，然后重启：

```bash
sudo vi /opt/b16bufferc/appsettings.json
sudo systemctl restart buffer-c
```

## 运维命令

```bash
sudo systemctl status buffer-c     # 查看状态
sudo systemctl restart buffer-c    # 重启
sudo systemctl stop buffer-c       # 停止
sudo journalctl -u buffer-c -f     # 实时日志
sudo journalctl -u buffer-c -n 50  # 最近 50 条日志
```
