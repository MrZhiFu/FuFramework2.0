// FuFramework 构建管线（Jenkins）
// 前置条件：Jenkins 节点已装 Unity 2022.3.33f1c1，并设置环境变量 UNITY_PATH 指向 Unity.exe。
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
        choice(name: 'PUBLISH_STATUS', choices: ['release', 'gray', 'disabled'], description: '发布状态（仅写入 versions.json）')
        booleanParam(name: 'FIRST_PACKAGE_PARTIAL', defaultValue: false, description: '部分首包（仅 PkgAndRes）')
        string(name: 'FIRST_PACKAGE_TAGS', defaultValue: '', description: '首包标签（分号分隔，如 core）')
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

                    if (isUnix()) {
                        sh "\"${env.UNITY_PATH}\" ${unityArgs}"
                    } else {
                        bat "\"${env.UNITY_PATH}\" ${unityArgs}"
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
