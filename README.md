# PragFy — Seu dinheiro, sem mistério

Startup **PragFy** (Startup One · FIAP 2TDS).

## O problema

A maioria dos brasileiros não tem sobra no fim do mês, e muitos estão endividados no cartão, no cheque especial ou no carnê. Os apps de finanças costumam partir de quem já tem dinheiro para investir.

## A solução

O PragFy conecta as contas pelo **Open Finance** e usa **IA para entender a situação real** de cada pessoa. Ele mostra **onde dá para economizar** e monta o plano da fase em que ela está:

| Fase | Para quem | O que o app faz |
|---|---|---|
| 1 · Sair do vermelho | Quem tem dívidas caras | Diz que não é hora de investir e monta um plano de quitação: simulação mês a mês, estratégia (maior juros ou menor dívida), uso do 13º e guia para renegociar |
| 2 · Criar um colchão | Quem não tem dívidas, mas também não tem reserva | Reserva em metas (R$ 500 → 1 mês → 3 meses de gastos), com prazo calculado a partir das economias |
| 3 · Fazer o dinheiro crescer | Quem já tem sobra e reserva | Proporção da carteira por classe de investimento, ajustada pela IA |

> O PragFy não indica produtos financeiros: mostra proporções, caminhos e explicações para o usuário decidir.

## Repositório

```
apps/mobile/     app em React Native + Expo (Android, iOS e web)
src/             API em .NET 10: Api, Domain, Infrastructure, AppHost (Aspire) e ServiceDefaults
tests/           testes do domínio e da API
prototipo/       protótipo navegável da fase de prototipação (no ar em https://tiny-squirrel-c134ec.netlify.app)
docs/            arquitetura e decisões
```

A arquitetura, as tecnologias e o motivo de cada escolha estão em [docs/arquitetura.md](docs/arquitetura.md).

## Como rodar

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js LTS](https://nodejs.org) e [Docker Desktop](https://www.docker.com/products/docker-desktop/) aberto.

Para subir o PostgreSQL e a API e abrir o painel do Aspire:

```bash
dotnet run --project src/PragFy.AppHost
```

Para rodar o app em outro terminal:

```bash
cd apps/mobile
npm install
npx expo start
```

No terminal do Expo, a tecla `w` abre o app no navegador. Para abrir no celular, leia o QR code com o Expo Go.

> **Windows PowerShell:**
> - Se aparecer "a execução de scripts foi desabilitada neste sistema", use `npx.cmd` e `npm.cmd` no lugar de `npx` e `npm`.
> - Se `npx` não for reconhecido logo depois de instalar o Node, abra um terminal novo.

Para rodar os testes:

```bash
dotnet test
```

---

Diego Pinheiro de Melo · Grupo 65 · 2TDS
