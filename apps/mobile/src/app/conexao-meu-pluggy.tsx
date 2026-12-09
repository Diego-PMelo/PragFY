import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect } from 'react';

import { aguardandoVoltaDoWidget, cadastrarItem } from '@/api/conectarMeuPluggy';
import { recarregarDadosBancarios } from '@/api/consultas';
import { Carregando } from '@/componentes/ui';

/**
 * A página do widget volta para cá (pragfy://conexao-meu-pluggy?itemId=...). Quem cadastra o item é a tela que abriu o
 * navegador; no Android o link também abre esta rota, que então só volta. Se o app abrir pelo link sem ninguém esperando
 * (o navegador perdeu a sessão, por exemplo), conclui a conexão aqui e mostra os bancos.
 */
export default function RetornoDoMeuPluggy() {
  const qc = useQueryClient();
  const { itemId } = useLocalSearchParams<{ itemId?: string }>();

  useEffect(() => {
    void (async () => {
      if (itemId && !aguardandoVoltaDoWidget()) {
        await cadastrarItem(itemId);
        await recarregarDadosBancarios(qc);
        router.replace('/conexoes');
      } else if (router.canGoBack()) {
        router.back();
      } else {
        router.replace('/conexoes');
      }
    })();
  }, [itemId, qc]);

  return <Carregando texto="Concluindo a conexão" />;
}
