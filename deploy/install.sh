#!/bin/bash
set -e

INSTALL_DIR="/opt/b16bufferc"
SERVICE_NAME="buffer-c"

echo "========================================="
echo "  Buffer C 部署安装脚本"
echo "========================================="
echo ""

# Check root
if [ "$EUID" -ne 0 ]; then
    echo "请用 sudo 运行: sudo bash install.sh"
    exit 1
fi

echo "[1/5] 停止已有服务..."
systemctl stop $SERVICE_NAME 2>/dev/null || true

echo "[2/5] 复制程序文件..."
mkdir -p "$INSTALL_DIR/data"
cp -r linux-x64/* "$INSTALL_DIR/"
chmod +x "$INSTALL_DIR/B16BufferC.App"

echo "[3/5] 安装 systemd 服务..."
cp buffer-c.service /etc/systemd/system/

echo "[4/5] 配置防火墙 (如有)..."
if command -v ufw &>/dev/null; then
    ufw allow 5000/tcp comment "Buffer C SECS-II HSMS" 2>/dev/null || true
    ufw allow 5001/tcp comment "Buffer C Web UI" 2>/dev/null || true
fi

echo "[5/5] 启动服务..."
systemctl daemon-reload
systemctl enable $SERVICE_NAME
systemctl start $SERVICE_NAME

echo ""
echo "========================================="
echo "  安装完成"
echo "========================================="
echo ""
echo "服务状态:   sudo systemctl status $SERVICE_NAME"
echo "查看日志:   sudo journalctl -u $SERVICE_NAME -f"
echo "Web 界面:   http://<服务器IP>:5001"
echo "SECS-II:    <服务器IP>:5000 (HSMS)"
echo "数据库:     $INSTALL_DIR/data/buffer-c.db"
echo "配置文件:   $INSTALL_DIR/appsettings.json"
echo ""
