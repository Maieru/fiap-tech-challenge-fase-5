# FIAP X — Tecnologias propostas

Para a [Fase 5](Enunciado/Proposta%20do%20Tech%20Challenge%20Fase%205.md), a recomendação é usar **PostgreSQL** para os dados relacionais, **Apache Kafka** para a comunicação assíncrona, **ASP.NET Core** para as APIs e **AWS** para a infraestrutura em nuvem. O processamento fica em um **.NET Worker Service** que executa o FFmpeg.

Essa combinação permite consultar o histórico enquanto os vídeos são processados e aumentar o número de processadores sem replicar as APIs na mesma proporção. A [separação dos microsserviços](separacao-dos-microsservicos.md) detalha os contratos e as responsabilidades. Este documento explica as escolhas técnicas e propõe como executar o sistema localmente e na AWS.

## Tecnologias por componente

| Componente | Tecnologia proposta | Papel no FIAP X |
| --- | --- | --- |
| Auth Service | C#, ASP.NET Core Web API e Identity | Cadastrar usuários, verificar credenciais e emitir tokens de acesso JWT. |
| Video Service | C#, ASP.NET Core Web API e EF Core | Receber vídeos, manter o histórico, autorizar downloads e coordenar notificações. |
| Video Processor | C#, .NET Worker Service, FFmpeg e `System.IO.Compression` | Consumir pedidos, extrair imagens, criar o ZIP e publicar o resultado. |
| Persistência | PostgreSQL com Npgsql | Armazenar contas, metadados, estados e registros de mensageria. |
| Mensageria | Apache Kafka com `Confluent.Kafka` | Distribuir pedidos entre processadores e comunicar mudanças de estado. |
| Arquivos | MinIO localmente e Amazon S3 na AWS | Guardar vídeos originais e ZIPs em armazenamento de objetos. |
| E-mail | Mailpit localmente e Amazon SES na AWS | Avisar o proprietário quando o processamento falha. |
| Frontend | React e TypeScript | Oferecer login, envio, acompanhamento e download. |

## Por que essas tecnologias?

### ASP.NET Core e .NET para o backend

A proposta usa **.NET 10 LTS** como base dos três serviços. A [política de suporte da Microsoft](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) prevê manutenção dessa versão até novembro de 2028. A equipe pode compartilhar ferramentas de compilação, testes e diagnóstico, mantendo cada serviço em uma imagem Docker independente.

O Auth Service usa o ASP.NET Core Identity para gerenciar contas e validar credenciais. Como os [tokens padrão da API do Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0) têm formato próprio, o serviço precisa configurar um emissor de JWT para cumprir o contrato entre as APIs. O Video Service valida o token e usa o identificador do usuário para restringir consultas e downloads.

O [Worker Service](https://learn.microsoft.com/en-us/dotnet/core/extensions/workers) executa o consumidor Kafka em segundo plano. Só a imagem do Video Processor precisa incluir o FFmpeg. Para preservar o comportamento do [protótipo](codigo-original.md), o processador extrai uma imagem PNG por segundo com `fps=1` e reúne as imagens em um ZIP.

### PostgreSQL para contas e histórico

Na primeira versão, uma instância PostgreSQL pode hospedar dois bancos, cada um com credenciais e migrações próprias. As APIs usam Entity Framework Core com o [provedor Npgsql](https://www.npgsql.org/efcore/).

| Banco proposto | Serviço responsável | Dados |
| --- | --- | --- |
| `auth_db` | Auth Service | Contas, e-mails, hashes de senha e demais dados de identidade. |
| `video_db` | Video Service | Proprietário, chaves dos arquivos, estado, datas, mensagens pendentes e eventos já consumidos. |

O Video Service consegue gravar o vídeo como `Pending` e o pedido de processamento na mesma transação do PostgreSQL. Essa técnica, chamada *Transactional Outbox*, permite retomar a publicação após uma indisponibilidade do Kafka. O Video Processor recebe pelo comando os dados de que precisa e dispensa acesso aos dois bancos.

Para a consulta mais frequente da tela de histórico, a proposta inicial é um índice por usuário e data de envio. A equipe pode avaliar a necessidade de Redis depois de medir a latência dessa consulta.

### Apache Kafka para pedidos e eventos

O Video Service publica `ProcessVideo` em `video.commands`. Os processadores do grupo `video-processor` dividem as partições desse tópico e publicam os eventos de início, conclusão e falha em `video.events`. O grupo `video-service` consome esses eventos e atualiza o histórico. O [cliente Confluent.Kafka para .NET](https://docs.confluent.io/kafka-clients/dotnet/current/overview.html) atende aos dois serviços.

O Kafka mantém os registros durante o período de retenção e permite retomar o consumo a partir de uma posição salva. A equipe precisa dimensionar a retenção, acompanhar o atraso dos consumidores e tratar mensagens repetidas. A chave `videoId` relaciona as mensagens ao vídeo. Vídeos e ZIPs permanecem no armazenamento de objetos.

Para a demonstração, a proposta é começar com duas partições em `video.commands` e dois processadores. Dois vídeos atribuídos a partições diferentes podem ser processados em paralelo. Com esse desenho, uma terceira instância só receberá trabalho se houver mais partições disponíveis.

## Do ambiente local à AWS

O Docker Compose permite testar o fluxo completo antes de contratar serviços em nuvem. A coluna da AWS descreve a implantação proposta.

| Função | Desenvolvimento local | AWS |
| --- | --- | --- |
| Execução das APIs e do processador | Contêineres Docker | Amazon ECS com AWS Fargate, um serviço por microsserviço |
| Distribuição das imagens | Build local | Amazon Elastic Container Registry (ECR) |
| Acesso às APIs | Portas locais | [Application Load Balancer](https://docs.aws.amazon.com/AmazonECS/latest/developerguide/alb.html) com rotas para as duas APIs |
| Banco relacional | PostgreSQL em contêiner | [Amazon RDS for PostgreSQL](https://docs.aws.amazon.com/AmazonRDS/latest/UserGuide/CHAP_PostgreSQL.html) |
| Mensageria | Apache Kafka em contêiner | [Amazon Managed Streaming for Apache Kafka (MSK)](https://docs.aws.amazon.com/msk/latest/developerguide/what-is-msk.html) |
| Vídeos e ZIPs | MinIO | Amazon S3 com acesso privado |
| Frontend | Servidor de desenvolvimento do React | Arquivos estáticos em bucket S3 separado, distribuídos pelo Amazon CloudFront |
| E-mail de falha | Mailpit para capturar mensagens de teste | Amazon Simple Email Service (SES) |
| Observabilidade | Logs dos contêineres e métricas da aplicação | Amazon CloudWatch para logs, métricas e alarmes |

### Cuidados na implantação

- **Processamento.** Dimensionar CPU, memória e [disco temporário do Fargate](https://docs.aws.amazon.com/AmazonECS/latest/developerguide/fargate-task-storage.html) com vídeos de teste. Durante a compactação, o original, os PNGs e o ZIP podem ocupar o disco ao mesmo tempo. Limitar a quantidade de trabalhos simultâneos por instância com base nesse pico.
- **Acesso aos arquivos.** Atribuir uma [função IAM por serviço do ECS](https://docs.aws.amazon.com/AmazonECS/latest/developerguide/task-iam-roles.html). O Auth Service dispensa acesso aos vídeos. Para o download, o Video Service pode verificar o proprietário e o estado `Completed` antes de gerar uma [URL pré-assinada do S3](https://docs.aws.amazon.com/AmazonS3/latest/userguide/using-presigned-url.html) de curta duração.
- **Conexão com o Kafka.** Validar a conectividade entre o ECS e o MSK na rede privada. Para autenticação via IAM, configurar o [assinador da AWS para clientes .NET](https://docs.aws.amazon.com/msk/latest/developerguide/configure-clients-for-iam-access-control.html) nos serviços que publicam ou consomem mensagens.
- **Notificações.** Verificar a identidade de envio e os destinatários da demonstração enquanto a conta estiver no [ambiente de testes do SES](https://docs.aws.amazon.com/ses/latest/dg/request-production-access.html). Uma falha no envio do e-mail deve repetir apenas a notificação.

### Custo da demonstração

O principal ponto de atenção é o **Amazon MSK**. Mesmo com poucos vídeos, o MSK Serverless cobra por hora de cluster e por hora de partição, além do volume de dados e do armazenamento. A [tabela de preços do MSK](https://aws.amazon.com/msk/pricing/) detalha os componentes da cobrança.

Para o trabalho acadêmico, a recomendação é manter o ambiente diário no Docker Compose. Antes de provisionar a AWS, estimar o custo na região escolhida considerando também RDS, Fargate, balanceador, rede e armazenamento. Definir uma janela de demonstração e remover os recursos temporários ao final.

## Qualidade e entrega

- **Testes.** Usar xUnit para validar as transições de estado e a autorização por proprietário. Nos testes de integração, usar Testcontainers para iniciar PostgreSQL e Kafka e verificar a publicação de pedidos pendentes e o consumo de eventos duplicados.
- **CI/CD.** Usar GitHub Actions para compilar, executar testes e gerar as imagens Docker. Na etapa de entrega para a AWS, publicar as imagens no ECR e atualizar os serviços do ECS.
- **Infraestrutura.** Versionar a configuração local do Docker Compose e descrever os recursos da AWS em Terraform para reproduzir o ambiente da apresentação.
- **Monitoramento.** Acompanhar o tempo entre upload e conclusão, o atraso de cada grupo Kafka, os pedidos pendentes na tabela de saída e a taxa de falhas do FFmpeg. Incluir o `videoId` nos logs dos dois serviços para rastrear um processamento.
