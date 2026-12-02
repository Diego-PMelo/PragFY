import { useQuery } from '@tanstack/react-query';

import { useSessao } from '@/sessao/sessao';

import { api, type Config, type Diagnostico, type Eu, type OpcoesDiagnostico } from './client';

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
};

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
