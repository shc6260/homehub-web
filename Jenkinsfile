pipeline {
    agent any
    options {
        disableConcurrentBuilds()
        buildDiscarder(logRotator(numToKeepStr: '10', artifactNumToKeepStr: '3'))
    }
    parameters {
        string(name: 'DEPLOY_HOST', defaultValue: '', description: 'Static files LXC IP address')
    }
    stages {
        stage('Build and test') {
            steps {
                sh 'rm -rf artifacts && mkdir -p artifacts/wwwroot'
                sh 'docker build --target artifact --output type=local,dest=artifacts/wwwroot .'
                sh 'test -s artifacts/wwwroot/index.html && test -d artifacts/wwwroot/_framework'
                sh 'tar -czf artifacts/homehub-web.tar.gz -C artifacts/wwwroot .'
                archiveArtifacts artifacts: 'artifacts/homehub-web.tar.gz', fingerprint: true
            }
        }
        stage('Deploy') {
            steps {
                withCredentials([sshUserPrivateKey(credentialsId: 'static-deploy-ssh', keyFileVariable: 'SSH_KEY', usernameVariable: 'SSH_USER')]) {
                    sh '''
                        set -eu
                        case "$DEPLOY_HOST" in
                            ''|*[!0-9.]*) echo "Set DEPLOY_HOST to the LXC IPv4 address"; exit 1 ;;
                        esac
                        target="$SSH_USER@$DEPLOY_HOST"
                        remote=$(ssh -i "$SSH_KEY" -o BatchMode=yes -o StrictHostKeyChecking=yes "$target" 'mktemp -d /srv/static/web/.homehub-stage.XXXXXXXX')
                        trap 'ssh -i "$SSH_KEY" -o BatchMode=yes -o StrictHostKeyChecking=yes "$target" "rm -rf -- $remote" || true' EXIT
                        scp -i "$SSH_KEY" -o BatchMode=yes -o StrictHostKeyChecking=yes artifacts/homehub-web.tar.gz "$target:$remote/site.tar.gz"
                        ssh -i "$SSH_KEY" -o BatchMode=yes -o StrictHostKeyChecking=yes "$target" "set -eu; mkdir $remote/site; tar -xzf $remote/site.tar.gz -C $remote/site; test -s $remote/site/index.html; test -d $remote/site/_framework; rsync -r --delete --delay-updates --chmod=D755,F644 $remote/site/ /srv/static/web/homehub/"
                    '''
                }
            }
        }
    }
    post {
        always {
            sh 'rm -rf artifacts'
        }
    }
}
