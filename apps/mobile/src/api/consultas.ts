import { useQuery, type QueryClient } from '@tanstack/react-query';

import { useSessao } from '@/sessao/sessao';

import {
  api,
  type Catalogo,
  type CategoriaInfo,
  type Conexao,
  type CredenciaisMeuPluggy,
  type Conta,
  type Config,
  type Diagnostico,
  type DividaDetalhe,
  type Eu,
  type Extrato,
  type Fatura,
  type Investimento,
  type MesDaEvolucao,
  type Notificacao,
  type Patrimonio,
  type OpcoesDiagnostico,
  type Analise,
  type Economias,
  type Leitura,
  type Plano,
  type Renegociacao,
  type Transacao,
  type TransacaoDetalhe,
} from './client';

async function exigir<T>(promessa: Promise<{ data?: T; response: Response }>): Promise<T> {
  const { data, response } = await promessa;
  if (!response.ok || data === undefined) throw new Error(`A API respondeu ${response.status}`);
  return data;
}

/** Como `exigir`, mas `null` quando a API responde 404: o que o usuário ainda não fez (diagnóstico, plano, leitura). */
async function exigirOuNulo<T>(promessa: Promise<{ data?: T; response: Response }>): Promise<T | null> {
  const { data, response } = await promessa;
  if (response.status === 404) return null;
  if (!response.ok || !data) throw new Error(`A API respondeu ${response.status}`);
  return data;
}

export const chaves = {
  config: ['config'] as const,
  eu: ['eu'] as const,
  diagnostico: ['diagnostico'] as const,
  opcoes: ['diagnostico', 'opcoes'] as const,
  categorias: ['categorias'] as const,
  conexoes: ['conexoes'] as const,
  meuPluggy: ['meu-pluggy'] as const,
  contas: ['contas'] as const,
  investimentos: ['investimentos'] as const,
  patrimonio: ['patrimonio'] as const,
  transacao: (id: string) => ['transacao', id] as const,
  divida: (id: string) => ['divida', id] as const,
  fatura: ['fatura'] as const,
  faturaPaga: (transacaoId: string) => ['fatura', 'paga', transacaoId] as const,
  extrato: (mes: string) => ['extrato', mes] as const,
  evolucao: ['evolucao'] as const,
  pendentes: ['pendentes'] as const,
  notificacoes: ['notificacoes'] as const,
};

/** Recarrega tudo o que muda quando chegam dados do banco ou uma transação é classificada. */
export async function recarregarDadosBancarios(qc: QueryClient) {
  await Promise.all(['conexoes', 'contas', 'investimentos', 'patrimonio', 'divida', 'fatura', 'transacao', 'extrato', 'evolucao', 'pendentes', 'notificacoes', 'plano'].map((k) => qc.invalidateQueries({ queryKey: [k] })));
}

/** Uma consulta dos dados da conta: só roda com alguém logado. */
function useDaConta<T>(queryKey: readonly unknown[], buscar: () => Promise<T>) {
  const logado = useSessao((s) => !!s.tokens);
  return useQuery({ queryKey, enabled: logado, queryFn: buscar });
}

/** Catálogo de categorias e um índice por id (nome, cor). */
export function useCategorias() {
  const consulta = useQuery({
    queryKey: chaves.categorias,
    staleTime: Infinity,
    queryFn: (): Promise<Catalogo> => exigir(api.GET('/api/categorias')),
  });
  const indice = new Map<string, CategoriaInfo>();
  consulta.data?.receitas.forEach((c) => indice.set(c.id, c));
  consulta.data?.grupos.forEach((g) => g.categorias.forEach((c) => indice.set(c.id, c)));
  consulta.data?.transferencias.forEach((c) => indice.set(c.id, c));
  /** Categorias que não são gasto nem receita (fatura, entre contas, caixinha): ficam fora do Entrou/Saiu. */
  const transferencias = new Set(consulta.data?.transferencias.map((c) => c.id));
  return { ...consulta, indice, transferencias };
}

export const useConexoes = () => useDaConta<Conexao[]>(chaves.conexoes, () => exigir(api.GET('/api/conexoes')));

/** As credenciais do Meu Pluggy da conta: se tem, e de onde vêm (o secret nunca volta). */
export const useCredenciaisMeuPluggy = () => useDaConta<CredenciaisMeuPluggy>(chaves.meuPluggy, () => exigir(api.GET('/api/eu/meu-pluggy')));

export const useContas = () => useDaConta<Conta[]>(chaves.contas, () => exigir(api.GET('/api/contas')));

/** Caixinhas e investimentos que o banco informa, com o valor líquido de hoje. */
export const useInvestimentos = () => useDaConta<Investimento[]>(chaves.investimentos, () => exigir(api.GET('/api/investimentos')));

/** Quanto o usuário tem: na conta, guardado, investido, e quanto deve. */
export const usePatrimonio = () => useDaConta<Patrimonio>(chaves.patrimonio, () => exigir(api.GET('/api/patrimonio')));

export const useTransacao = (id: string) =>
  useDaConta<TransacaoDetalhe>(chaves.transacao(id), () => exigir(api.GET('/api/transacoes/{id}', { params: { path: { id } } })));

/** Um empréstimo em detalhe: parcelas, o que falta pagar e as parcelas pagas no extrato. */
export const useDivida = (id: string) =>
  useDaConta<DividaDetalhe>(chaves.divida(id), () => exigir(api.GET('/api/dividas/{id}', { params: { path: { id } } })));

/** A fatura aberta de cada cartão, separada em fixos e compras. */
export const useFatura = () => useDaConta<Fatura[]>(chaves.fatura, () => exigir(api.GET('/api/cartao/fatura')));

/** A fatura que um pagamento quitou: o ciclo que fechou antes dele, com os itens por categoria. */
export const useFaturaPaga = (transacaoId: string) =>
  useDaConta<Fatura>(chaves.faturaPaga(transacaoId), () =>
    exigir(api.GET('/api/cartao/fatura/paga/{transacaoId}', { params: { path: { transacaoId } } })),
  );

/** Mês no formato AAAA-MM. */
export const useExtrato = (mes: string) =>
  useDaConta<Extrato>(chaves.extrato(mes), () => exigir(api.GET('/api/transacoes', { params: { query: { mes } } })));

/** Os meses fechados (até o mês passado), do mais antigo ao mais recente: receitas, despesas, dívidas e investido. */
export const useEvolucao = () =>
  useDaConta<MesDaEvolucao[]>(chaves.evolucao, () => exigir(api.GET('/api/evolucao', { params: { query: { meses: 24 } } })));

export const usePendentes = () => useDaConta<Transacao[]>(chaves.pendentes, () => exigir(api.GET('/api/transacoes/pendentes')));

/** Plano da fase do usuário; `null` enquanto ele não responde o diagnóstico. */
export const usePlano = () => useDaConta<Plano | null>(['plano'], () => exigirOuNulo(api.GET('/api/plano')));

export const useRenegociacao = (id: string) =>
  useDaConta<Renegociacao>(['renegociar', id], () => exigir(api.GET('/api/dividas/{id}/renegociar', { params: { path: { id } } })));

/** Última leitura da IA; `null` se ainda não foi feita. */
export const useLeitura = () => useDaConta<Leitura | null>(['leitura'], () => exigirOuNulo(api.GET('/api/ia/leitura')));

export const useEconomias = () => useDaConta<Economias>(['economias'], () => exigir(api.GET('/api/ia/economias')));

export const useAnalises = () => useDaConta<Analise[]>(['analises'], () => exigir(api.GET('/api/analises')));

export const useNotificacoes = () => useDaConta<Notificacao[]>(chaves.notificacoes, () => exigir(api.GET('/api/notificacoes')));

/** Edição em execução e funcionalidades ligadas. */
export function useConfig() {
  return useQuery({ queryKey: chaves.config, queryFn: (): Promise<Config> => exigir(api.GET('/api/config')) });
}

export const useEu = () => useDaConta<Eu>(chaves.eu, () => exigir(api.GET('/api/eu')));

/** Diagnóstico do usuário logado; `null` se ainda não respondeu. */
export const useDiagnostico = () => useDaConta<Diagnostico | null>(chaves.diagnostico, () => exigirOuNulo(api.GET('/api/diagnostico')));

export function useOpcoesDiagnostico() {
  return useQuery({
    queryKey: chaves.opcoes,
    staleTime: Infinity,
    queryFn: (): Promise<OpcoesDiagnostico> => exigir(api.GET('/api/diagnostico/opcoes')),
  });
}

/**
 * Estado da IA para as telas:
 * - `disponivel`: o servidor tem a chave da Claude (decisão da edição / do dono do servidor);
 * - `ativada`: o usuário deixou a IA ligada na aba Conta;
 * - `ligada`: as duas coisas. Só com ela as telas mostram o que é de IA; desligada, a IA some do app.
 */
export function useIA() {
  const config = useConfig();
  const eu = useEu();
  const disponivel = !!config.data?.iaConfigurada;
  const ativada = eu.data?.preferencias?.iaAtivada ?? true;
  return { disponivel, ativada, ligada: disponivel && ativada, carregando: config.isPending || eu.isPending };
}
