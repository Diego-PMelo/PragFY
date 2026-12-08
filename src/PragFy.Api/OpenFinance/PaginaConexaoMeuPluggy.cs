namespace PragFy.Api.OpenFinance;

/// <summary>
/// Página que o app abre no navegador do celular para ligar o Meu Pluggy da conta sem copiar o itemId.
/// O app passa, no fragmento da URL, o token do widget (de POST /api/eu/meu-pluggy/token-conexao) e o endereço de
/// volta. A página abre o widget da Pluggy já no conector Meu Pluggy (id 200); a pessoa entra no Meu Pluggy e autoriza,
/// e a página volta para o app com o itemId (?itemId=...), que o app cadastra em POST /api/conexoes.
/// Só volta para esquemas do próprio app, nunca para um site.
/// </summary>
public static class PaginaConexaoMeuPluggy
{
    public const string Html = """
        <!doctype html>
        <html lang="pt-BR">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="referrer" content="no-referrer">
          <title>PragFy · Conectar o Meu Pluggy</title>
          <script src="https://cdn.pluggy.ai/pluggy-connect/latest/pluggy-connect.js"></script>
          <style>
            body { margin: 0; font-family: system-ui, -apple-system, Roboto, sans-serif; background: #120e48; color: #fff;
                   min-height: 100vh; display: flex; align-items: center; justify-content: center; text-align: center; }
            main { padding: 24px; max-width: 420px; }
            h1 { font-size: 22px; margin: 0 0 8px; }
            p { font-size: 16px; line-height: 1.5; opacity: .85; }
            a, button { display: inline-block; margin-top: 16px; padding: 12px 20px; border-radius: 12px; border: 0;
                        background: #fff; color: #120e48; font-size: 16px; font-weight: 700; text-decoration: none; }
          </style>
        </head>
        <body>
          <main>
            <h1>PragFy</h1>
            <p id="mensagem">Abrindo a conexão com o Meu Pluggy…</p>
            <button id="abrir" hidden>Tentar de novo</button>
            <button id="sair" hidden>Voltar ao PragFy</button>
          </main>
          <script>
            (function () {
              var p = new URLSearchParams(location.hash.slice(1));
              var token = p.get('token');
              var retorno = p.get('retorno') || '';
              // O token não fica no histórico do navegador
              history.replaceState(null, '', location.pathname);

              var mensagem = document.getElementById('mensagem');
              var abrir = document.getElementById('abrir');
              var sair = document.getElementById('sair');
              var doApp = /^(pragfy|pragfy-comercial|exp|exps):\/\//.test(retorno);
              var concluido = false;

              function voltar(parametros) {
                concluido = true;
                var separador = retorno.indexOf('?') >= 0 ? '&' : '?';
                location.replace(retorno + separador + new URLSearchParams(parametros).toString());
              }

              if (!token || !doApp) {
                mensagem.textContent = 'Este link não é válido. Volte ao PragFy e toque em "Conectar meus bancos" de novo.';
                return;
              }
              if (typeof PluggyConnect === 'undefined') {
                mensagem.textContent = 'Não foi possível carregar a Pluggy. Confira a internet e volte ao PragFy para tentar de novo.';
                return;
              }

              function iniciar() {
                abrir.hidden = true;
                sair.hidden = true;
                mensagem.textContent = 'Entre no seu Meu Pluggy e autorize o PragFy a ler os seus bancos.';
                new PluggyConnect({
                  connectToken: token,
                  includeSandbox: false,
                  connectorIds: [200],
                  selectedConnectorId: 200,
                  onSuccess: function (dados) {
                    mensagem.textContent = 'Pronto! Voltando ao PragFy…';
                    voltar({ itemId: dados.item.id });
                  },
                  onError: function (erro) {
                    if (concluido) return;
                    voltar({ erro: (erro && erro.message) || 'A Pluggy não concluiu a conexão.' });
                  },
                  onClose: function () {
                    if (concluido) return;
                    mensagem.textContent = 'A conexão foi fechada antes de terminar.';
                    abrir.hidden = false;
                    sair.hidden = false;
                  }
                }).init();
              }

              abrir.onclick = iniciar;
              sair.onclick = function () { voltar({ cancelado: '1' }); };
              iniciar();
            })();
          </script>
        </body>
        </html>
        """;
}
