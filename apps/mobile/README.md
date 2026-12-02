# App PragFy

App em React Native + Expo. Um código só gera as versões Android, iOS e web.

## Rodar

Antes, suba a API: `dotnet run --project src/PragFy.AppHost` na raiz do repositório.

```bash
npm install
npx expo start
```

- **Navegador:** tecle `w`.
- **Celular:** leia o QR code com o Expo Go. A API precisa estar acessível pela rede: inicie com `EXPO_PUBLIC_API_URL=http://<ip-do-computador>:5080 npx expo start`.

## Organização

```
src/app/      telas (Expo Router: cada arquivo é uma rota)
src/api/      cliente da API; schema.d.ts é gerado do OpenAPI
src/tema/     cores do PragFy (as mesmas do protótipo)
```

## Comandos

| Comando | O que faz |
|---|---|
| `npm run gerar:api` | Regera `src/api/schema.d.ts` a partir de http://localhost:5080/openapi/v1.json (API no ar) |
| `npm run typecheck` | Checa os tipos |
| `npm run lint` | Lint |

Use `npx expo install <pacote>` para adicionar dependências: ele escolhe a versão compatível com o SDK do Expo.
