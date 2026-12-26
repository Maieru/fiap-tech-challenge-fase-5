# FIAP X · Frontend

Aplicação React e TypeScript com Vite. O [Compose local](../../README.md) inicia o frontend em [127.0.0.1:5173](http://127.0.0.1:5173) junto com os microsserviços. O perfil Docker Compose do Visual Studio também aponta para o frontend.

## Fluxo de uso

- **Cadastro e login** usam e-mail e senha. O cadastro exige de 12 a 128 caracteres e entra automaticamente na conta. O JWT fica no `sessionStorage` da aba até expirar ou o usuário sair.
- **Enviar vídeo** aceita um arquivo por vez, por seleção ou arraste. O limite é de 100 MiB. Os formatos aceitos são MP4, AVI, MOV, MKV, WMV, FLV e WEBM.
- **Histórico** permite buscar pelo nome, filtrar pelo status e atualizar manualmente. Enquanto houver vídeos na fila ou em processamento, a lista é consultada a cada três segundos. O original fica disponível desde o envio. O ZIP só aparece após a conclusão.
- **Detalhes do vídeo** aparecem ao clicar no nome do arquivo no Histórico. O painel mostra o início, o fim e a duração do processamento, a quantidade de imagens, a disponibilidade do ZIP e o motivo de uma eventual falha. O traço indica um dado indisponível.
- **Excluir vídeo** exige confirmação. Clique na lixeira do Histórico para remover o original e todos os ZIPs gerados, inclusive quando o processamento ainda está em andamento.

## Desenvolvimento com Node.js

Para executar o frontend fora do contêiner, use Node.js 22.12+ ou 24 e npm. Na raiz do repositório, inicie os serviços e deixe a porta 5173 livre para o Vite.

```powershell
docker compose -f src/docker-compose.yml stop frontend
docker compose -f src/docker-compose.yml up -d --build auth-service video-service video-processor
cd src/Frontend
npm ci
npm run dev
```

O navegador usa a mesma origem para as páginas e as requisições. O proxy do Vite encaminha `/auth` para `http://127.0.0.1:15126` e `/videos` para `http://127.0.0.1:15127`. Para executar as APIs pelo .NET, defina `AUTH_API_URL=http://localhost:5126` e `VIDEO_API_URL=http://localhost:5127` no ambiente do Vite antes de iniciá-lo.

## Verificação

Com as dependências instaladas, execute `npm run test:coverage` em `src/Frontend` para testar a interface com respostas HTTP simuladas. O Vitest gera `coverage/lcov.info` para o SonarCloud. Esses testes dispensam o Docker.

Com o ambiente local em execução e as dependências instaladas, rode os comandos em `src/Frontend`.

```powershell
npm run build
npx playwright install chromium
npm test
```

No Windows com Edge instalado, é possível pular a instalação do Chromium definindo `$env:BROWSER_CHANNEL = 'msedge'` antes de `npm test`.

Os testes Playwright usam as APIs reais em localhost e criam contas e envios de teste. Use um ambiente de desenvolvimento descartável. O arquivo `tests/amostra.mp4` contém dois segundos de cor sólida, gerados com FFmpeg. Os testes comparam os bytes do original e conferem se o ZIP inclui o primeiro PNG.

O build gera os arquivos estáticos em `dist/`. Para hospedá-los fora do Vite, o servidor deve encaminhar as rotas das APIs e servir `index.html` nas demais rotas da aplicação.
