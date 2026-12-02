# Protótipo navegável do PragFy

Protótipo de média fidelidade usado na atividade de prototipação da Startup One (FIAP 2TDS · Fase 4).

**Acesse:** https://tiny-squirrel-c134ec.netlify.app

## Perfis de exemplo

O protótipo traz 3 perfis fictícios, um em cada fase. Para trocar de perfil, use o painel ao lado do celular (no computador) ou a tela **Conta**:

- **Maria:** renda de R$ 2.350, rotativo do cartão e cheque especial (fase 1)
- **Ana:** renda de R$ 3.100, sem dívidas, mas sobra só R$ 60 (fase 2)
- **Diego:** renda de R$ 8.700, com sobra para investir (fase 3)

Todos os dados e bancos são fictícios.

## Como rodar

Não há build nem dependências: é HTML, CSS e JavaScript puro. Dentro desta pasta:

```bash
python -m http.server 5510
```

Depois abra http://localhost:5510. Abrir o `index.html` direto no navegador também funciona.

## Estrutura

```
index.html            casca do app, moldura de celular e painel de apresentação
css/                  app.css (base) · v2.css · v3.css (componentes por versão)
js/data.js            categorias, bancos, classes de investimento e regras da carteira
js/credito.js         conteúdo de "Dívidas e crédito"
js/personas.js        os 3 perfis de exemplo (transações, dívidas, economias, análises)
js/screens.js         todas as telas e as regras (simulação de dívidas, metas, carteira)
js/app.js             roteador por hash, estado e eventos
assets/               logo
prints/               prints das telas usados na entrega
ferramentas/          scripts para refazer os prints (shots.ps1) e o PDF da entrega em entrega/, fora do Git (fill_template.py)
```

**Modo de captura:** `?shot=1&p=maria#/plano` abre a tela sem moldura e sem animações. Parâmetros extras: `scroll`, `c`, `open` e `ask`.
