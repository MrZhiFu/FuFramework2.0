// FuFramework 构建管线（Jenkins）
// 前置条件：Jenkins 节点已装 Unity 2022.3.33f1c1，并设置环境变量 UNITY_PATH 指向 Unity.exe。
// 资源加密：在 Jenkins 创建 Secret text 凭据（默认 ID：fu-resource-encryption-key），
// 值与构建机的 FU_RESOURCE_ENCRYPTION_KEY / FU_SAVE_ENCRYPTION_KEY 相同；本文件通过 withCredentials 注入，不把密钥写进仓库。
// 需要 Jenkins Credentials Binding 插件；未启用对应加密的 Job 可把凭据 ID 参数留空。
// 注意：不要给 Unity 传 -quit——构建需要域重载后续跑，带 -quit 会被入口直接拒绝。

pipeline {
    agent any

    options {
        timestamps()
        disableConcurrentBuilds()
        buildDiscarder(logRotator(numToKeepStr: '30'))
    }

    parameters {
        choice(name: 'PLATFORM', choices: ['Android', 'iOS', 'Windows', 'WebGL'], description: '目标平台')
        choice(name: 'SCOPE', choices: ['PkgOnly', 'PkgAndRes', 'ResOnly', 'EmptyPkg'], description: '构建范围')
        string(name: 'VARIANT', defaultValue: 'release', description: '构建模式（dev / release / 自定义）')
        choice(name: 'ENVIRONMENT', choices: ['test', 'pre', 'production'], description: '环境')
        string(name: 'CHANNEL_ID', defaultValue: '0', description: '渠道编号')
        string(name: 'APP_VERSION', defaultValue: '', description: '应用版本号；留空沿用 PlayerSettings')
        string(name: 'BUILD_NUMBER_LOCK', defaultValue: '0', description: 'versionCode；0 表示沿用当前值')
        booleanParam(name: 'UPLOAD', defaultValue: false, description: '构建后上传资源')
        booleanParam(name: 'PUBLISH', defaultValue: false, description: '上传后切版本指针')
        choice(name: 'PUBLISH_STATUS', choices: ['release', 'gray', 'disabled'], description: '发布状态：release 切主指针 / gray 只写灰度配置 / disabled 记录并禁止再次发布')
        booleanParam(name: 'FIRST_PACKAGE_PARTIAL', defaultValue: false, description: '部分首包（仅 PkgAndRes）')
        string(name: 'FIRST_PACKAGE_TAGS', defaultValue: '', description: '首包标签（分号分隔，如 core）')
        string(name: 'RESOURCE_ENCRYPTION_CREDENTIAL_ID', defaultValue: 'fu-resource-encryption-key', description: 'Jenkins Secret text 凭据 ID（资源加密密钥）；未启用加密时留空')
        string(name: 'SAVE_ENCRYPTION_CREDENTIAL_ID', defaultValue: '', description: 'Jenkins Secret text 凭据 ID（存档加密密钥）；未启用存档加密时留空')
    }

    stages {
        stage('生成构建请求') {
            steps {
                script {
                    if (!env.UNITY_PATH) {
                        error('缺少环境变量 UNITY_PATH（Unity.exe 绝对路径）。')
                    }

                    if (isUnix()) {
                        sh 'mkdir -p Unity/Builds/Requests'
                    } else {
                        bat 'if not exist Unity\\Builds\\Requests mkdir Unity\\Builds\\Requests'
                    }

                    def requestFile = "Unity/Builds/Requests/${env.BUILD_TAG}.json"
                    def requestJson = """{
  "platform": "${params.PLATFORM}",
  "scope": "${params.SCOPE}",
  "variant": "${params.VARIANT}",
  "environmentId": "${params.ENVIRONMENT}",
  "channelId": ${params.CHANNEL_ID},
  "version": "${params.APP_VERSION}",
  "buildNumber": ${params.BUILD_NUMBER_LOCK},
  "outputKind": "",
  "outputRoot": "Builds",
  "upload": ${params.UPLOAD},
  "publish": ${params.PUBLISH},
  "publishStatus": "${params.PUBLISH_STATUS}",
  "firstPackagePartial": ${params.FIRST_PACKAGE_PARTIAL},
  "firstPackageTags": "${params.FIRST_PACKAGE_TAGS}"
}"""
                    writeFile file: requestFile, text: requestJson
                    env.FU_BUILD_REQUEST = requestFile
                }
            }
        }

        stage('Unity 构建') {
            steps {
                script {
                    // BuildRequest 用平台编号（Windows），Unity -buildTarget 需要真实目标名（StandaloneWindows64）。
                    def unityTarget = [Android: 'Android', iOS: 'iOS', Windows: 'StandaloneWindows64', WebGL: 'WebGL'][params.PLATFORM]
                    def unityArgs = [
                        '-batchmode',
                        '-nographics',
                        "-buildTarget", unityTarget,
                        '-executeMethod', 'FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine',
                        '-buildRequest', env.FU_BUILD_REQUEST,
                        '-logFile', "${WORKSPACE}/unity-build.log",
                    ].join(' ')

                    def runUnity = {
                        if (isUnix()) {
                            sh "\"${env.UNITY_PATH}\" ${unityArgs}"
                        } else {
                            bat "\"${env.UNITY_PATH}\" ${unityArgs}"
                        }
                    }

                    // 密钥从 Jenkins Secret text 凭据注入子进程环境；日志中会被掩码。
                    def resourceCredentialId = params.RESOURCE_ENCRYPTION_CREDENTIAL_ID?.trim()
                    def saveCredentialId     = params.SAVE_ENCRYPTION_CREDENTIAL_ID?.trim()
                    def runWithSaveKey = {
                        if (saveCredentialId) {
                            withCredentials([string(credentialsId: saveCredentialId, variable: 'FU_SAVE_ENCRYPTION_KEY')]) {
                                runUnity()
                            }
                        } else {
                            runUnity()
                        }
                    }
                    if (resourceCredentialId) {
                        withCredentials([string(credentialsId: resourceCredentialId, variable: 'FU_RESOURCE_ENCRYPTION_KEY')]) {
                            runWithSaveKey()
                        }
                    } else {
                        runWithSaveKey()
                    }
                }
            }
        }
    }

    post {
        always {
            archiveArtifacts artifacts: 'unity-build.log,Unity/Logs/**/state.json,Unity/Logs/**/manifest.json,Unity/Builds/**/manifest.json', allowEmptyArchive: true
        }
    }
}
