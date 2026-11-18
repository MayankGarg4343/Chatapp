
pipeline {
    agent any

    options {
        timestamps()
        timeout(time: 30, unit: 'MINUTES')
    }

    environment {
        REGISTRY = "dockercontainerpractice-gdfvepeggefmdwes.azurecr.io"
        ACR_NAME = "dockercontainerpractice"
        AZURE_SUBSCRIPTION_ID = "06bd843a-1daf-42de-8098-16a83d65f23a"
        RESOURCE_GROUP = "docker-practice"
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Set Image Tag') {
            steps {
                script {
                    env.IMAGE_TAG = sh(
                        script: 'git rev-parse --short=12 HEAD',
                        returnStdout: true
                    ).trim()

                    env.API_IMAGE = "${env.REGISTRY}/chatapp-api:${env.IMAGE_TAG}"
                    env.FRONTEND_IMAGE = "${env.REGISTRY}/chatapp-frontend:${env.IMAGE_TAG}"

                    echo "Image tag: ${env.IMAGE_TAG}"
                }
            }
        }

        stage('Validate Project Files') {
            steps {
                sh '''
                    test -f ChatApp.Api/Dockerfile
                    test -f frontend/Dockerfile
                    test -f frontend/nginx.conf
                    echo "Required ChatApp files found."
                '''
            }
        }

        stage('Build and Test API') {
            steps {
                sh '''
                    docker run --rm \
                      -v "$WORKSPACE:/src" \
                      -w /src \
                      mcr.microsoft.com/dotnet/sdk:10.0 \
                      dotnet test ChatApp.slnx
                '''
            }
        }

        stage('Build Docker Images') {
            steps {
                sh '''
                    docker build \
                      -f ChatApp.Api/Dockerfile \
                      -t "$API_IMAGE" .

                    docker build \
                      -f frontend/Dockerfile \
                      -t "$FRONTEND_IMAGE" .
                '''
            }
        }

        stage('Validate Frontend Nginx') {
            steps {
                sh '''
                    docker run --rm \
                      --add-host chatapp-api:127.0.0.1 \
                      --entrypoint nginx \
                      "$FRONTEND_IMAGE" -t
                '''
            }
        }

        stage('Login to Azure and Push Images') {
            steps {
                sh '''
                    set -e

                    az login --identity --allow-no-subscriptions

                    az account set \
                      --subscription "$AZURE_SUBSCRIPTION_ID"

                    az acr login \
                      --name "$ACR_NAME" \
                      --resource-group "$RESOURCE_GROUP"

                    docker push "$API_IMAGE"
                    docker push "$FRONTEND_IMAGE"

                    echo "Both ChatApp images pushed successfully."
                '''
            }
        }
    }

    post {
        success {
            echo 'ChatApp CI pipeline and ACR image publishing completed successfully!'
        }
        failure {
            echo 'ChatApp CI/CD pipeline failed. Check the stage logs.'
        }
    }
}
