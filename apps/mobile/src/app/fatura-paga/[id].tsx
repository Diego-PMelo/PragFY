import { useLocalSearchParams } from 'expo-router';

import { useFaturaPaga } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { FaturaDoCartao } from '@/componentes/fatura';
import { Aviso, Carregando, Tela } from '@/componentes/ui';

/**
 * A fatura que um pagamento quitou: o ciclo que fechou antes dele, com os fixos e as compras por categoria.
 * As compras do cartão só contam no Saiu aqui, pelo pagamento (o dinheiro saiu da conta nesse dia).
 */
export default function TelaDaFaturaPaga() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const consulta = useFaturaPaga(id);

  if (consulta.isPending) return <Carregando />;
  if (consulta.isError)
    return (
      <Tela>
        <Cabecalho voltar titulo="Fatura paga" />
        <Aviso>Não foi possível carregar a fatura deste pagamento: {consulta.error.message}</Aviso>
      </Tela>
    );

  return (
    <Tela>
      <Cabecalho voltar titulo="Fatura paga" sub="O que este pagamento quitou" />
      <FaturaDoCartao f={consulta.data} />
    </Tela>
  );
}
