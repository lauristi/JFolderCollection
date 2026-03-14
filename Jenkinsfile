pipeline {
    agent any
    options {
        skipDefaultCheckout(false)
    }
    environment {
        JELLYFIN_CONTAINER    = 'jellyfin'
        PROJECT_NAME          = 'JFolderCollection'
        INTERNAL_PLUGIN_PATH  = "/config/plugins/${PROJECT_NAME}"
    }
    stages {

        stage('01 - Checkout') {
            steps {
                checkout([$class: 'GitSCM',
                    branches: scm.branches,
                    extensions: [[$class: 'WipeWorkspace']],
                    userRemoteConfigs: scm.userRemoteConfigs
                ])
            }
        }

        stage('01.1 - Versioning') {
            steps {
                script {
                    def fullVersion = "1.0.0.${env.BUILD_NUMBER}"
                    echo "📌 Definindo versão: ${fullVersion}"

                    // CORREÇÃO: Aplica o BUILD_VERSION no manifest.build.json,
                    // não no manifest.json.
                    //
                    // manifest.json      → versão fixa, lido pelo Jellyfin como repositório.
                    //                      Nunca alterado pelo Jenkins.
                    //                      Atualizado MANUALMENTE ao publicar nova versão estável.
                    //
                    // manifest.build.json → contém BUILD_VERSION, substituído a cada build.
                    //                       É este arquivo que é copiado para o container Jellyfin.
                    sh "sed -i 's/BUILD_VERSION/${fullVersion}/g' manifest.build.json"
                    sh "sed -i 's/BUILD_VERSION/${fullVersion}/g' JFolderCollection/Configuration/configPage.html"
                }
            }
        }

        stage('02 - Build Plugin') {
            steps {
                script {
                    echo "🛠️ Compilando via Dockerfile..."
                    sh "docker build --no-cache --pull --build-arg VERSION=1.0.0.${env.BUILD_NUMBER} -t jfolder-builder:latest ."
                    sh "docker create --name temp-jfolder jfolder-builder:latest"
                    sh "mkdir -p ./publish"
                    sh "docker cp temp-jfolder:/app/. ./publish/"
                    sh "docker rm temp-jfolder"

                    // Validação: garante que a DLL foi gerada antes de prosseguir.
                    // Sem isso, um build silenciosamente vazio apagaria o plugin no Jellyfin.
                    sh "test -f ./publish/JFolderCollection.dll || (echo '❌ DLL não encontrada!' && exit 1)"

                    // Copia o manifest com versão real para o publish,
                    // sobrescrevendo o manifest.json gerado pelo dotnet publish (se houver).
                    sh "cp manifest.build.json ./publish/manifest.json"

                    echo "✅ Publish validado:"
                    sh "ls -la ./publish/"
                }
            }
        }

        stage('03 - Deploy & Restart') {
            steps {
                script {
                    sh "docker start ${JELLYFIN_CONTAINER} || true"

                    echo "🔥 Limpando versão anterior do plugin..."
                    sh "docker exec -u 0 ${JELLYFIN_CONTAINER} rm -rf ${INTERNAL_PLUGIN_PATH}/*"

                    echo "🚀 Injetando v1.0.0.${env.BUILD_NUMBER}..."
                    sh "docker cp ./publish/. ${JELLYFIN_CONTAINER}:${INTERNAL_PLUGIN_PATH}/"

                    echo "🔑 Ajustando permissões..."
                    sh "docker exec -u 0 ${JELLYFIN_CONTAINER} chown -R 1000:1000 ${INTERNAL_PLUGIN_PATH}"

                    echo "🔄 Reiniciando Jellyfin..."
                    sh "docker restart ${JELLYFIN_CONTAINER}"
                }
            }
        }
    }

    post {
        always {
            sh "rm -rf publish || true"
            cleanWs()
        }
        success {
            echo "✅ Deploy de JFolderCollection v1.0.0.${env.BUILD_NUMBER} realizado com sucesso."
        }
        failure {
            echo "❌ Falha no deploy. Verifique os logs acima."
        }
    }
}
