password：123456
alias:fukey
aliasPassword：123456

huawei.keystore:
  alias: huaweikey
  密码：不写入仓库；构建时从环境变量 FU_KEYSTORE_PASS / FU_KEYALIAS_PASS 读取（测试值由本机用户级环境变量提供）
  用途：渠道身份测试（huawei），与 user.keystore 不同证书