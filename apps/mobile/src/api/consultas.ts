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

function useLogado() {
  return useSessao((s) => !!s.tokens);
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

export function useConexoes() {
  return useQuery({ queryKey: chaves.conexoes, enabled: useLogado(), queryFn: (): Promise<Conexao[]> => exigir(api.GET('/api/conexoes')) });
}

/** As credenciais do Meu Pluggy da conta: se tem, e de onde vêm (o secret nunca volta). */
export function useCredenciaisMeuPluggy() {
  return useQuery({
    queryKey: chaves.meuPluggy,
    enabled: useLogado(),
    queryFn: (): Promise<CredenciaisMeuPluggy> => exigir(api.GET('/api/eu/meu-pluggy')),
  });
}

export function useContas() {
  return useQuery({ queryKey: chaves.contas, enabled: useLogado(), queryFn: (): Promise<Conta[]> => exigir(api.GET('/api/contas')) });
}

/** Caixinhas e investimentos que o banco informa, com o valor líquido de hoje. */
export function useInvestimentos() {
  return useQuery({
    queryKey: chaves.investimentos,
    enabled: useLogado(),
    queryFn: (): Promise<Investimento[]> => exigir(api.GET('/api/investimentos')),
  });
}

/** Quanto o usuário tem: na conta, guardado, investido, e quanto deve. */
export function usePatrimonio() {
  return useQuery({
    queryKey: chaves.patrimonio,
    enabled: useLogado(),
    queryFn: (): Promise<Patrimonio> => exigir(api.GET('/api/patrimonio')),
  });
}

export function useTransacao(id: string) {
  return useQuery({
    queryKey: chaves.transacao(id),
    enabled: useLogado(),
    queryFn: (): Promise<TransacaoDetalhe> => exigir(api.GET('/api/transacoes/{id}', { params: { path: { id } } })),
  });
}

/** Um empréstimo em detalhe: parcelas, o que falta pagar e as parcelas pagas no extrato. */
export function useDivida(id: string) {
  return useQuery({
    queryKey: chaves.divida(id),
    enabled: useLogado(),
    queryFn: (): Promise<DividaDetalhe> => exigir(api.GET('/api/dividas/{id}', { params: { path: { id } } })),
  });
}

/** A fatura aberta de cada cartão, separada em fixos e compras. */
export function useFatura() {
  return useQuery({
    queryKey: chaves.fatura,
    enabled: useLogado(),
    queryFn: (): Promise<Fatura[]> => exigir(api.GET('/api/cartao/fatura')),
  });
}

/** A fatura que um pagamento quitou: o ciclo que fechou antes dele, com os itens por categoria. */
export function useFaturaPaga(transacaoId: string) {
  return useQuery({
    queryKey: chaves.faturaPaga(transacaoId),
    enabled: useLogado(),
    queryFn: (): Promise<Fatura> => exigir(api.GET('/api/cartao/fatura/paga/{transacaoId}', { params: { path: { transacaoId } } })),
  });
}

/** Mês no formato AAAA-MM. */
export function useExtrato(mes: string) {
  return useQuery({
    queryKey: chaves.extrato(mes),
    enabled: useLogado(),
    queryFn: (): Promise<Extrato> => exigir(api.GET('/api/transacoes', { params: { query: { mes } } })),
  });
}

/** Os meses fechados (até o mês passado), do mais antigo ao mais recente: receitas, despesas, dívidas e investido. */
export function useEvolucao() {
  return useQuery({
    queryKey: chaves.evolucao,
    enabled: useLogado(),
    queryFn: (): Promise<MesDaEvolucao[]> => exigir(api.GET('/api/evolucao', { params: { query: { meses: 24 } } })),
  });
}

export function usePendentes() {
  return useQuery({ queryKey: chaves.pendentes, enabled: useLogado(), queryFn: (): Promise<Transacao[]> => exigir(api.GET('/api/transacoes/pendentes')) });
}

/** Plano da fase do usuário; `null` enquanto ele não responde o diagnóstico. */
export function usePlano() {
  return useQuery({
    queryKey: ['plano'],
    enabled: useLogado(),
    queryFn: async (): Promise<Plano | null> => {
      const { data, response } = await api.GET('/api/plano');
      if (response.status === 404) return null;
      if (!response.ok || !data) throw new Error(`A API respondeu ${response.status}`);
      return data;
    },
  });
}

export function useRenegociacao(id: string) {
  return useQuery({
    queryKey: ['renegociar', id],
    enabled: useLogado(),
    queryFn: (): Promise<Renegociacao> => exigir(api.GET('/api/dividas/{id}/renegociar', { params: { path: { id } } })),
  });
}

/** Última leitura da IA; `null` se ainda não foi feita. */
export function useLeitura() {
  return useQuery({
    queryKey: ['leitura'],
    enabled: useLogado(),
    queryFn: async (): Promise<Leitura | null> => {
      const { data, response } = await api.GET('/api/ia/leitura');
      if (response.status === 404) return null;
      if (!response.ok || !data) throw new Error(`A API respondeu ${response.status}`);
      return data;
    },
  });
}

export function useEconomias() {
  return useQuery({ queryKey: ['economias'], enabled: useLogado(), queryFn: (): Promise<Economias> => exigir(api.GET('/api/ia/economias')) });
}

export function useAnalises() {
  return useQuery({ queryKey: ['analises'], enabled: useLogado(), queryFn: (): Promise<Analise[]> => exigir(api.GET('/api/analises')) });
}

export function useNotificacoes() {
  return useQuery({
    queryKey: chaves.notificacoes,
    enabled: useLogado(),
    queryFn: (): Promise<Notificacao[]> => exigir(api.GET('/api/notificacoes')),
  });
}

/** Edição em execução e funcionalidades ligadas. */
export function useConfig() {
  return useQuery({ queryKey: chaves.config, queryFn: (): Promise<Config> => exigir(api.GET('/api/config')) });
}

export function useEu() {
  const logado = useSessao((s) => !!s.tokens);
  return useQuery({ queryKey: chaves.eu, enabled: logado, queryFn: (): Promise<Eu> => exigir(api.GET('/api/eu')) });
}

/** Diagnóstico do usuário logado; `null` se ainda não respondeu. */
export function useDiagnostico() {
  const logado = useSessao((s) => !!s.tokens);
  return useQuery({
    queryKey: chaves.diagnostico,
    enabled: logado,
    queryFn: async (): Promise<Diagnostico | null> => {
      const { data, response } = await api.GET('/api/diagnostico');
      if (response.status === 404) return null;
      if (!response.ok || !data) throw new Error(`A API respondeu ${response.status}`);
      return data;
    },
  });
}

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
