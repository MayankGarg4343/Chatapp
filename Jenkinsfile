
node {
    def testReport = 'TestResults/ChatAppTests.junit.xml'

    try {
        stage('Checkout') {
            checkout scmGit(
                branches: [[name: '*/ci-test-failure-demo']],
                extensions: [],
                userRemoteConfigs: [[
                    credentialsId: 'chatapp-github-readoly',
                    url: 'https://github.com/MayankGarg4343/Chatapp.git'
                ]]
            )
        }

        stage('Restore') {
            sh 'dotnet restore ChatApp.slnx'
        }
        
        
stage('SonarQube Begin') {
    withSonarQubeEnv('SonarQube-ChatApp') {
        withCredentials([
            string(credentialsId: 'sonarqube-chatapp-token', variable: 'SONAR_TOKEN')
        ]) {
            sh '''
                cd "$WORKSPACE"
                export PATH="/opt/jenkins-dotnet-tools:$PATH"

                dotnet sonarscanner begin \
                  /k:"ChatApp" \
                  /d:sonar.host.url="$SONAR_HOST_URL" \
                  /d:sonar.token="$SONAR_TOKEN" \
                  /d:sonar.cs.opencover.reportsPaths="**/coverage.opencover.xml"
            '''
        }
    }
}


        stage('Build') {
            sh 'dotnet build ChatApp.slnx --configuration Release --no-restore'
        }

        

stage('Test') {
    sh '''
        mkdir -p TestResults

        dotnet test ChatApp.slnx \
            --configuration Release \
            --no-build \
            --logger "trx;LogFileName=ChatAppTests.trx" \
            --results-directory TestResults \
            --collect:"XPlat Code Coverage" \
            -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=opencover
    '''
}


        
        
stage('SonarQube End') {
    withSonarQubeEnv('SonarQube-ChatApp') {
        withCredentials([
            string(credentialsId: 'sonarqube-chatapp-token', variable: 'SONAR_TOKEN')
        ]) {
            sh '''
                cd "$WORKSPACE"
                export PATH="/opt/jenkins-dotnet-tools:$PATH"

                dotnet sonarscanner end \
                  /d:sonar.token="$SONAR_TOKEN"
            '''
        }
    }
}

        
stage('Quality Gate') {
    timeout(time: 5, unit: 'MINUTES') {
        def qg = waitForQualityGate()
        if (qg.status != 'OK') {
            error "SonarQube Quality Gate failed: ${qg.status}"
        }
    }
}


        stage('Convert Test Results') {
            sh '''
                python3 - <<'PY'
import xml.etree.ElementTree as ET
from pathlib import Path

files = list(Path("TestResults").glob("*.trx"))
if not files:
    raise SystemExit("No TRX test result file found")

root = ET.parse(files[0]).getroot()
ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
counters = root.find(".//t:Counters", ns)
if counters is None:
    raise SystemExit("TRX Counters not found")

total = int(counters.get("total", "0"))
passed = int(counters.get("passed", "0"))
failed = int(counters.get("failed", "0"))
errors = int(counters.get("error", "0"))
skipped = int(counters.get("notExecuted", "0"))

if total == 0:
    raise SystemExit("No tests were executed")

testsuite = ET.Element("testsuite", {
    "name": "ChatApp",
    "tests": str(total),
    "failures": str(failed),
    "errors": str(errors),
    "skipped": str(skipped),
    "time": "0"
})

for result in root.findall(".//t:UnitTestResult", ns):
    test = ET.SubElement(testsuite, "testcase", {
        "name": result.get("testName", "unnamed"),
        "classname": "ChatApp",
        "time": "0"
    })
    outcome = result.get("outcome", "")
    if outcome == "Failed":
        failure = ET.SubElement(test, "failure", {
            "message": result.get("errorMessage", "Test failed")
        })
        failure.text = result.get("errorStackTrace", "")

Path("TestResults/ChatAppTests.junit.xml").write_text(
    ET.tostring(testsuite, encoding="unicode"),
    encoding="utf-8"
)

print(f"Converted {total} tests: {passed} passed, "
      f"{failed} failed, {skipped} skipped")
PY
            '''
        }

        stage('Publish API') {
            sh '''
                dotnet publish ChatApp.Api/ChatApp.Api.csproj \
                    --configuration Release \
                    --no-restore \
                    --output publish/ChatApp.Api
            '''
        }

        stage('Archive API Artifacts') {
            archiveArtifacts(
                artifacts: 'publish/ChatApp.Api/**',
                followSymlinks: false,
                fingerprint: true
            )
        }

        stage('Stage API on Backend') {
            sshagent(credentials: ['chatapp-backend-ssh']) {
                sh '''
                    set -eu

                    ssh -o BatchMode=yes \
                        -o StrictHostKeyChecking=yes \
                        azureuser@10.10.2.4 \
                        'mkdir -p /home/azureuser/chatapp-staging/ChatApp.Api'

                    rsync -az --delete \
                        -e "ssh -o BatchMode=yes -o StrictHostKeyChecking=yes" \
                        publish/ChatApp.Api/ \
                        azureuser@10.10.2.4:/home/azureuser/chatapp-staging/ChatApp.Api/
                '''
            }
        }

        stage('Deploy API with Rollback') {
            sshagent(credentials: ['chatapp-backend-ssh']) {
                sh '''
                    set -eu

                    ssh -o BatchMode=yes \
                        -o StrictHostKeyChecking=yes \
                        azureuser@10.10.2.4 'bash -s' <<'REMOTE'
set -eu
umask 027

BASE=/home/azureuser
STAGING="$BASE/chatapp-staging/ChatApp.Api"
RELEASES="$BASE/chatapp-releases"
CURRENT="$BASE/chatapp-current"
SERVICE=chatapp-api.service

mkdir -p "$RELEASES"
exec 9>"$BASE/.chatapp-deploy.lock"
flock -n 9 || {
    echo "Another deployment is running"
    exit 1
}

test -f "$STAGING/ChatApp.Api.dll"
test -f "$STAGING/ChatApp.Api.deps.json"

PREVIOUS=""
if [ -L "$CURRENT" ]; then
    PREVIOUS=$(readlink -f "$CURRENT")
fi

RELEASE="$RELEASES/release-$(date +%Y%m%d-%H%M%S)-$$"
mkdir "$RELEASE"
rsync -a "$STAGING/" "$RELEASE/"
diff -qr "$STAGING/" "$RELEASE/"

switch_release() {
    TEMP_LINK="$BASE/.chatapp-current-$$"
    ln -s "$1" "$TEMP_LINK"
    mv -Tf "$TEMP_LINK" "$CURRENT"
}

health_check() {
    i=0
    while [ "$i" -lt 30 ]; do
        if curl --fail --silent \
            http://127.0.0.1:8080/ >/dev/null; then
            return 0
        fi
        i=$((i + 1))
        sleep 2
    done
    return 1
}

switch_release "$RELEASE"

if sudo -n systemctl restart "$SERVICE" &&
   sudo -n systemctl is-active --quiet "$SERVICE" &&
   health_check; then
    echo "Deployment successful: $RELEASE"
else
    echo "Deployment failed; attempting rollback"

    if [ -n "$PREVIOUS" ] && [ -d "$PREVIOUS" ]; then
        switch_release "$PREVIOUS"
        sudo -n systemctl restart "$SERVICE"
        sudo -n systemctl is-active --quiet "$SERVICE"
        health_check
        echo "Rollback completed"
    else
        echo "ERROR: No previous release is available"
    fi

    exit 1
fi
REMOTE
                '''
            }
        }

    } finally {
        if (fileExists(testReport)) {
            junit(
                testResults: testReport,
                allowEmptyResults: true
            )
        }
    }
}
