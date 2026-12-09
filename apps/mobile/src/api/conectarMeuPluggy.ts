import { useQueryClient } from '@tanstack/react-query';
import * as Linking from 'expo-linking';
import * as WebBrowser from 'expo-web-browser';
import { useState } from 'react';

import { API_URL, api, detalheDoProblema } from './client';
import { recarregarDadosBancarios } from './consultas';

/** Rota do app para onde a página do widget volta (pragfy://conexao-meu-pluggy, ou exp://.../--/conexao-meu-pluggy no Expo Go). */
export const ROTA_RETORNO = 'conexao-meu-pluggy';

/**
 * Se a tela que abriu o widget está esperando a volta. No Android, o link de volta também abre a rota de retorno:
 * enquanto isto for verdade, quem cadastra o item é a tela que abriu o navegador, e a rota só volta.
 */
let aguardandoVolta = false;
export const aguardandoVoltaDoWidget = () => aguardandoVolta;

export type ResultadoConexao =
  | { tipo: 'conectado'; mensagem: string }
  | { tipo: 'cancelado' }
  | { tipo: 'erro'; mensagem: string };

/** Cadastra no PragFy o item que o widget devolveu e já sincroniza. O mesmo item de novo conta como conectado. */
export async function cadastrarItem(itemId: string): Promise<ResultadoConexao> {
  const { data, error, response } = await api.POST('/api/conexoes', { body: { itemId } });
  if (response.ok && data) {
    return {
      tipo: 'conectado',
      mensagem: `Bancos conectados: ${data.transacoesNovas} transações trazidas, ${data.pendentes} para classificar.`,
    };
  }
  const detalhe = detalheDoProblema(error);
  if (response.status === 409 && detalhe === 'Este itemId já está cadastrado.') {
    return { tipo: 'conectado', mensagem: 'Seu Meu Pluggy já estava conectado. Os bancos novos entram na próxima atualização.' };
  }
  return { tipo: 'erro', mensagem: detalhe ?? `Não foi possível conectar (${response.status}).` };
}

/**
 * Liga o Meu Pluggy da conta sem copiar o itemId: pede o token do widget à API, abre a página do widget no navegador
 * do celular (já no conector Meu Pluggy), e cadastra o item que ela devolve.
 */
export function useConectarMeuPluggy() {
  const qc = useQueryClient();
  const [conectando, setConectando] = useState(false);

  const conectar = async (): Promise<ResultadoConexao> => {
    setConectando(true);
    aguardandoVolta = true;
    try {
      const { data, error, response } = await api.POST('/api/eu/meu-pluggy/token-conexao');
      if (!response.ok || !data) {
        return { tipo: 'erro', mensagem: detalheDoProblema(error) ?? `Não foi possível abrir a conexão (${response.status}).` };
      }

      const retorno = Linking.createURL(ROTA_RETORNO);
      const fragmento = new URLSearchParams({ token: data.accessToken, retorno }).toString();
      const sessao = await WebBrowser.openAuthSessionAsync(`${API_URL}/conectar-meu-pluggy#${fragmento}`, retorno);
      if (sessao.type !== 'success') return { tipo: 'cancelado' };

      const { itemId, erro } = Linking.parse(sessao.url).queryParams ?? {};
      if (typeof itemId === 'string' && itemId) {
        const r = await cadastrarItem(itemId);
        await recarregarDadosBancarios(qc);
        return r;
      }
      if (typeof erro === 'string' && erro) return { tipo: 'erro', mensagem: `A Pluggy não concluiu a conexão: ${erro}` };
      return { tipo: 'cancelado' };
    } finally {
      aguardandoVolta = false;
      setConectando(false);
    }
  };

  return { conectar, conectando };
}
