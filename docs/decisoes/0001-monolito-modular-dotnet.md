# 0001 · Back-end como monolito modular em .NET 10

**Status:** aceita · 12/2026

## Contexto
O PragFy é desenvolvido por uma pessoa e precisa de uma API, jobs em segundo plano (sincronização, categorização, análise mensal) e integrações externas. O Diego escolheu C#.

## Decisão
- Um único serviço em **ASP.NET Core (.NET 10, LTS)**, dividido em projetos:
  - `Api`;
  - `Domain` (regras puras);
  - `Infrastructure` (banco e clientes externos);
  - `AppHost` (.NET Aspire, para o desenvolvimento).
- Os jobs rodam com **Hangfire** no mesmo processo, guardados no PostgreSQL.

## Consequências
- Um deploy, um banco e um painel. Fica simples de operar.
- O `Domain` não depende de nada externo, então as regras de dinheiro têm testes rápidos.
- Se um módulo precisar escalar sozinho, ele pode virar um serviço separado mais tarde.
