# fiap-tech-challenge-fase-5

## Executar localmente

Na raiz do repositório, inicie o ambiente de desenvolvimento com Docker Compose.

```powershell
docker compose -f src/docker-compose.yml up -d --build
```

Abra o [FIAP X](http://127.0.0.1:5173), crie uma conta e envie um vídeo por vez. Em **Histórico**, acompanhe o processamento, baixe o original ou escolha **Baixar ZIP** quando o vídeo estiver concluído.

O [guia do frontend](src/Frontend/README.md) explica como executar o React fora do Docker e testar o fluxo no navegador.

Em caso de falha no processamento, consulte a mensagem no [Mailpit local](http://127.0.0.1:8025). O [guia de notificações](docs/video-service.md#avisos-de-falha-por-e-mail) explica como simular uma falha e configurar o Azure Communication Services Email.

## Migração para o Azure

O [guia do GitHub Actions](infra/README.md) explica como configurar o acesso e executar o workflow **Gerenciar Azure**. A limpeza diária às **23h30 de Brasília** destrói as etapas posteriores ao shared, incluindo o banco de dados e as mensagens.

O [bootstrap do Terraform](infra/bootstrap/README.md) mantém o estado remoto e configura a federação com o GitHub Actions. A segunda etapa, [shared](infra/shared/README.md), define a rede, as identidades e o armazenamento dos vídeos em desenvolvimento.

O [platform](infra/platform/README.md) cria o ambiente do Container Apps e o registro de imagens. Depois dele, [database](infra/database/README.md) define o PostgreSQL privado, [messaging](infra/messaging/README.md) define os quatro hubs do protocolo Kafka e [notifications](infra/notifications/README.md) configura o envio de e-mails com domínio gerenciado pela Microsoft. As três etapas têm estados independentes e podem ser planejadas em paralelo.

Após messaging, [observability](infra/observability/README.md) configura o coletor interno, o Grafana e o monitoramento do Event Hubs. Em seguida, [applications](infra/applications/README.md) reúne o Azure API Management, as APIs, o processador e o frontend. Consulte os pré-requisitos de banco e imagens antes de provisionar.

O [plano de migração](docs/azure.md) descreve como os serviços usam Blob Storage, Event Hubs e Azure Communication Services Email. O Compose usa Azurite, Kafka e Mailpit sem exigir assinatura ou credenciais de nuvem.

Se já houver vídeos no ambiente anterior, [preserve e transfira os arquivos](docs/azure.md#preservar-arquivos-existentes) antes de trocar o armazenamento. O volume do Azurite começa vazio.

## Monitoramento

Abra o [painel FIAP X no Grafana](http://127.0.0.1:3000/d/fiap-x) com o usuário `admin` e a senha local `fiap-local-development`. Para escolher outra senha, defina `FIAP_GRAFANA_PASSWORD` antes da primeira inicialização do volume do Grafana.

O [guia de monitoramento](docs/monitoramento.md) explica como acompanhar o atraso dos consumidores Kafka, verificar as filas de rejeição, consultar logs e traces e habilitar a exportação fora do Compose.

## Documentação

Consulte a [estrutura do projeto](docs/estrutura-do-projeto.md) para localizar as soluções .NET, os microsserviços e os testes.

O [guia do Auth Service](docs/auth-service.md) mostra como criar uma conta, obter um JWT e usá-lo no Video Service pelo Docker Compose.
