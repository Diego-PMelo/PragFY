import createClient, { type Middleware } from 'openapi-fetch';

import { useSessao, type RespostaToken } from '@/sessao/sessao';

import type { components, paths } from './schema';

/**
 * Endereço da API. No navegador, o padrão (localhost) funciona.
 * No celular, com o Expo Go, use o IP do computador na rede, por exemplo:
 *   EXPO_PUBLIC_API_URL=http://192.168.0.10:5080 npx expo start
 */
export const API_URL = process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:5080';

/** Renova o token um minuto antes de vencer. */
const MARGEM_RENOVACAO_MS = 60_000;

let renovacaoEmAndamento: Promise<boolean> | null = null;

/** Troca o refreshToken por um token novo. Uma renovação por vez, mesmo com várias chamadas juntas. */
function renovarToken(): Promise<boolean> {
  renovacaoEmAndamento ??= (async () => {
    const { tokens, entrar, sair } = useSessao.getState();
    if (!tokens) return false;
    try {
      const r = await fetch(`${API_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: tokens.refreshToken }),
      });
      if (!r.ok) {
        await sair();
        return false;
      }
      await entrar((await r.json()) as RespostaToken);
      return true;
    } catch {
      return false;
    } finally {
      renovacaoEmAndamento = null;
    }
  })();
  return renovacaoEmAndamento;
}

/**
 * Os dois ganchos não devolvem nada: o openapi-fetch só aceita um retorno que seja
 * `instanceof Request`/`Response`. No Android, o fetch do Expo devolve uma resposta que não é
 * instância do `Response` global, e devolver a própria resposta derrubava toda chamada
 * ("onResponse: must return new Response()"). Sem retorno, ele segue com o objeto original.
 */
const autenticacao: Middleware = {
  async onRequest({ request }) {
    if (new URL(request.url).pathname.startsWith('/api/auth/')) return;

    let tokens = useSessao.getState().tokens;
    if (tokens && tokens.expiraEm - MARGEM_RENOVACAO_MS < Date.now()) {
      await renovarToken();
      tokens = useSessao.getState().tokens;
    }
    // Altera o próprio pedido: os cabeçalhos são mutáveis
    if (tokens) request.headers.set('Authorization', `Bearer ${tokens.accessToken}`);
  },

  async onResponse({ request, response }) {
    // Token recusado (expirou ou foi revogado): volta para o login
    if (response.status === 401 && !new URL(request.url).pathname.startsWith('/api/auth/')) {
      await useSessao.getState().sair();
    }
  },
};

/** Cliente tipado: os tipos vêm do OpenAPI da API (npm run gerar:api). */
export const api = createClient<paths>({ baseUrl: API_URL });
api.use(autenticacao);

type S = components['schemas'];
export type Config = S['ConfigResposta'];
export type Eu = S['EuResposta'];
export type Diagnostico = S['DiagnosticoResposta'];
export type RespostasDiagnostico = S['RespostasDiagnostico'];
export type OpcoesDiagnostico = S['OpcoesDiagnosticoResposta'];
export type Opcao = S['Opcao'];
export type Catalogo = S['CatalogoResposta'];
export type CategoriaInfo = S['CategoriaResposta'];
export type Conexao = S['ConexaoResposta'];
export type CredenciaisMeuPluggy = S['CredenciaisMeuPluggyResposta'];
export type Extrato = S['ExtratoResposta'];
export type Transacao = S['TransacaoResposta'];
export type TransacaoDetalhe = S['TransacaoDetalheResposta'];
export type Conta = S['ContaResposta'];
export type Investimento = S['InvestimentoResposta'];
export type Patrimonio = S['PatrimonioResposta'];
export type TotalPorDestino = S['TotalPorDestino'];
export type MesDaEvolucao = S['MesDaEvolucao'];
export type Notificacao = S['NotificacaoResposta'];
export type Divida = S['DividaResposta'];
export type DividaDetalhe = S['DividaDetalheResposta'];
export type Fatura = S['FaturaDetalhada'];
export type LancamentoDaFatura = S['LancamentoDaFatura'];
export type ParcelasDaCompra = S['ParcelasDaCompra'];
export type ComprasDaCategoria = S['ComprasDaCategoria'];
export type Plano = S['PlanoResposta'];
export type Renegociacao = S['SimulacaoRenegociacao'];
export type Leitura = S['LeituraResposta'];
export type Economias = S['EconomiasResposta'];
export type Analise = S['AnaliseResposta'];

/** Mensagem de um ProblemDetails da API (campo "detail"), quando houver. */
export function detalheDoProblema(corpo: unknown): string | null {
  return corpo && typeof corpo === 'object' && 'detail' in corpo && typeof corpo.detail === 'string' ? corpo.detail : null;
}

/** Erros de validação no formato ProblemDetails da API: { campo: [mensagens] }. */
export function errosDeValidacao(corpo: unknown): Record<string, string[]> {
  if (corpo && typeof corpo === 'object' && 'errors' in corpo && corpo.errors && typeof corpo.errors === 'object') {
    return corpo.errors as Record<string, string[]>;
  }
  return {};
}
