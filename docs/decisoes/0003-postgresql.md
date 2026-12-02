# 0003 · PostgreSQL como banco de dados

**Status:** aceita · 12/2026

## Contexto
Os dados são relacionais (usuário → conexões → contas → transações → categorias), e as contas com dinheiro exigem tipos exatos.

## Decisão
- **PostgreSQL** com **EF Core + Npgsql** e migrations versionadas.
- **Dinheiro:** valores em `numeric(14,2)`.

## Consequências
- É gratuito, roda local em Docker (o Aspire sobe o container) e tem versão gerenciada no Azure, no Brasil.
- O Hangfire usa o mesmo banco, então não é preciso outro serviço para as filas.
