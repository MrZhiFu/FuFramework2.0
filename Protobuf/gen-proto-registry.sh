#!/bin/bash
# 生成协议消息注册表（Game/AutoGen/Network/MessageRegistry.gen.cs）
# proto 变更或新增 [MessageHandler] 方法后必须重新运行本脚本。

CDPATH= cd -P "$(dirname "$0")" || exit 1
exec python3 gen-proto-registry.py
