import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useEffect } from 'react';

import { api } from '@/api/client';
import { recarregarDadosBancarios } from '@/api/consultas';
import { Carregando } from '@/componentes/ui';

/**
 * O widget da Belvo volta para cá (pragfy-comercial://conexao-belvo, pela API). Com a tela de bancos aberta embaixo,
 * só volta para ela, que conclui a conexão. Se o app estava fechado enquanto o usuário aprovava no banco, conclui
 * aqui e abre a tela de bancos.
 */
export default function RetornoDaConexao() {
  const qc = useQueryClient();
  useEffect(() => {
    if (router.canGoBack()) {
      router.back();
      return;
    }
    void (async () => {
      await api.POST('/api/conexoes/belvo/concluir');
      await recarregarDadosBancarios(qc);
      router.replace('/conexoes');
    })();
  }, [qc]);
  return <Carregando texto="Concluindo a conexão" />;
}
