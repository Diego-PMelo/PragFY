# 0005 · IA com a Claude API; contas feitas pelo código

**Status:** aceita · 12/2026

## Contexto
A IA tem 5 tarefas no app:
- interpretar o diagnóstico e o texto livre;
- sugerir economias;
- sugerir categorias;
- gerar a análise mensal;
- responder dúvidas educativas.

Os números do app (juros, prazos, proporções) precisam estar sempre certos.

## Decisão
- **Integração:** **Claude API** pelo SDK oficial em C# (`Anthropic`), modelo `claude-opus-5-5`, com `effort` ajustado por tarefa.
- **Formato das respostas:** saídas estruturadas (JSON com schema), validadas antes de salvar.
- **Custo:** prompt de sistema fixo com cache; Batch API para a análise mensal.
- **Cálculos:** a IA nunca calcula valores. Ela recebe os números prontos do domínio.
- **Dados enviados:** o mínimo possível, sem CPF, nome ou número de conta.

## Consequências
- Os valores mostrados são sempre os do domínio, que tem testes.
- O custo é por uso. Se a categorização em volume pesar, ela pode ir para o `claude-haiku-5-5`, depois de medir.
