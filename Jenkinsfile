
pipeline {
    agent any

    options {
        timestamps()
        timeout(time: 30, unit: 'MINUTES')
    }

    environment {
        API_IMAGE = "chatapp-api:${BUILD_NUMBER}"
        FRONTEND_IMAGE = "chatapp-frontend:${BUILD_NUMBER}"
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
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
                      dotnet test ChatApp.Api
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
              --entrypoint sh \
              "$FRONTEND_IMAGE" \
              -c 'sed "s/chatapp-api/127.0.0.1/g" /etc/nginx/conf.d/default.conf > /tmp/default.conf && nginx -t -c /etc/nginx/nginx.conf'
        '''
    }
}

    }

    post {
        success {
            echo 'ChatApp CI pipeline completed successfully!'
        }
        failure {
            echo 'ChatApp CI pipeline failed. Check the stage logs.'
        }
    }
}
