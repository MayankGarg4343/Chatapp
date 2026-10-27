
pipeline {
    agent any

    options {
        timestamps()
        skipDefaultCheckout(true)
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore') {
            steps {
                sh 'dotnet restore ChatApp.slnx'
            }
        }

        stage('Build') {
            steps {
                sh 'dotnet build ChatApp.slnx --configuration Release --no-restore'
            }
        }

        stage('Test') {
            steps {
                sh 'dotnet test ChatApp.slnx --configuration Release --no-build --logger "trx;LogFileName=ChatAppTests.trx" --results-directory TestResults'
            }
        }

        stage('Publish API') {
            steps {
                sh 'dotnet publish ChatApp.Api/ChatApp.Api.csproj --configuration Release --no-restore --output publish/ChatApp.Api'
            }
        }
    }
}
