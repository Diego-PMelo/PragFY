import { useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { AppState } from 'react-native';
import { create } from 'zustand';

import { useSessao } from '@/sessao/sessao';

import { api } from './client';
import { recarregarDadosBancarios } from './consultas';

/** Não busca de novo se buscou há menos que isto (a API também pula as conexões sincronizadas há menos de 5 minutos). */
const INTERVALO_MS = 5 * 60 * 1000;

/** Se o app está buscando os dados do banco agora (o Início mostra "Atualizando com o banco…"). */
export const useSincronizando = create<{ ativo: boolean }>(() => ({ ativo: false }));

let ultima = 0;

async function sincronizar(recarregar: () => Promise<void>) {
  if (useSincronizando.getState().ativo || Date.now() - ultima < INTERVALO_MS) return;
  ultima = Date.now();
  useSincronizando.setState({ ativo: true });
  try {
    const { data } = await api.POST('/api/conexoes/sincronizar');
    if (data && Number(data.sincronizadas) > 0) await recarregar();
  } catch {
    // Sem internet ou API fora: fica com os dados de antes; o botão "Sincronizar agora" continua em Conexões
  } finally {
    useSincronizando.setState({ ativo: false });
  }
}

/**
 * Busca os dados do banco (Meu Pluggy) ao abrir o app e quando ele volta para a frente.
 * Só traz o que o Meu Pluggy já recebeu do banco: ele atualiza cada banco a cada 24 horas.
 */
export function useSincronizarAoAbrir() {
  const qc = useQueryClient();
  const logado = useSessao((s) => !!s.tokens);
  useEffect(() => {
    if (!logado) return;
    const recarregar = () => recarregarDadosBancarios(qc);
    void sincronizar(recarregar);
    const assinatura = AppState.addEventListener('change', (estado) => {
      if (estado === 'active') void sincronizar(recarregar);
    });
    return () => assinatura.remove();
  }, [logado, qc]);
}
