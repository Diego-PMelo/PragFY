# 0006 · Hospedagem no Azure, região Brazil South

**Status:** aceita · 12/2026

## Contexto
O app guarda dados financeiros de brasileiros (LGPD) e o back é .NET. Estudantes da FIAP têm crédito no Azure for Students.

## Decisão
- **API:** Azure Container Apps.
- **Banco:** Azure Database for PostgreSQL Flexible Server.
- **Segredos:** Key Vault.
- **Logs e erros:** Application Insights.
- **Região:** tudo em **Brazil South**.

## Consequências
- Os dados ficam no Brasil, e a integração com .NET é direta.
- No desenvolvimento, os segredos ficam no `dotnet user-secrets` e nunca no Git.
- O deploy automático entra no Marco 6.
