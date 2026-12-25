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
        string(name: 'GRAY_RATIO', defaultValue: '', description: '灰度发布必填，整数 0–100，0 仅放行白名单')
        string(name: 'GRAY_SALT', defaultValue: '', description: '比例大于 0 时必填，灰度期间保持不变')
        string(name: 'GRAY_WHITELIST', defaultValue: '', description: '可选，设备 ID 白名单（分号或逗号分隔）')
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
                    def parseIntField = { String name, String raw ->
                        try {
                            return Integer.parseInt((raw ?: '').trim())
                        } catch (NumberFormatException ignored) {
                            error("${name} 必须是 32 位整数")
                        }
                    }
                    def request = [
                        platform: params.PLATFORM,
                        scope: params.SCOPE,
                        variant: params.VARIANT,
                        environmentId: params.ENVIRONMENT,
                        channelId: parseIntField('CHANNEL_ID', params.CHANNEL_ID),
                        version: params.APP_VERSION,
                        buildNumber: parseIntField('BUILD_NUMBER_LOCK', params.BUILD_NUMBER_LOCK),
                        outputKind: '',
                        outputRoot: 'Builds',
                        upload: params.UPLOAD,
                        publish: params.PUBLISH,
                        publishStatus: params.PUBLISH_STATUS,
                        firstPackagePartial: params.FIRST_PACKAGE_PARTIAL,
                        firstPackageTags: params.FIRST_PACKAGE_TAGS
                    ]

                    if (params.PUBLISH && params.PUBLISH_STATUS == 'gray') {
                        def raw = (params.GRAY_RATIO ?: '').trim()
                        if (!(raw ==~ /[0-9]+/)) {
                            error('GRAY_RATIO 必须填写 0–100 的整数')
                        }
                        def ratio = parseIntField('GRAY_RATIO', raw)
                        if (ratio > 100) {
                            error('GRAY_RATIO 不能超过 100')
                        }
                        def salt = params.GRAY_SALT ?: ''
                        if (ratio > 0 && (salt ==~ /(?U)\s*/)) {
                            error('GRAY_SALT 在灰度比例大于 0 时必填')
                        }
                        request.grayRatio = ratio
                        request.graySalt = salt
                        request.grayWhitelist = params.GRAY_WHITELIST ?: ''
                    }

                    def requestJson = groovy.json.JsonOutput.toJson(request)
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
                    ].join(' ')

                    def runUnity = {
                        def unix = isUnix()
                        def workspace = unix ? env.WORKSPACE : env.WORKSPACE.replace('\\', '/')
                        withEnv([
                            "FU_UNITY_PROJECT=${workspace}/Unity",
                            "FU_UNITY_REQUEST=${workspace}/${env.FU_BUILD_REQUEST}",
                            "FU_UNITY_LOG=${workspace}/unity-build.log"
                        ]) {
                            if (unix) {
                                sh('"$UNITY_PATH" ' + unityArgs + ' -projectPath "$FU_UNITY_PROJECT" -buildRequest "$FU_UNITY_REQUEST" -logFile "$FU_UNITY_LOG"')
                            } else {
                                bat('"%UNITY_PATH%" ' + unityArgs + ' -projectPath "%FU_UNITY_PROJECT%" -buildRequest "%FU_UNITY_REQUEST%" -logFile "%FU_UNITY_LOG%"')
                            }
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
