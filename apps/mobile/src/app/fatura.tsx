import { useFatura } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { FaturaDoCartao } from '@/componentes/fatura';
import { Aviso, Carregando, Tela, Texto } from '@/componentes/ui';

/** A fatura aberta de cada cartão: o que é fixo todo mês (assinaturas) e as compras por categoria, com as parcelas de cada compra. */
export default function TelaDaFatura() {
  const consulta = useFatura();

  if (consulta.isPending) return <Carregando />;
  if (consulta.isError)
    return (
      <Tela>
        <Cabecalho voltar titulo="Fatura do cartão" />
        <Aviso>Não foi possível carregar a fatura: {consulta.error.message}</Aviso>
      </Tela>
    );

  return (
    <Tela>
      <Cabecalho voltar titulo="Fatura do cartão" sub="O que é fixo todo mês e o que é compra" />
      {consulta.data.length === 0 ? <Texto fraco>Nenhum cartão de crédito nos bancos conectados.</Texto> : null}
      {consulta.data.map((f) => (
        <FaturaDoCartao key={f.contaId} f={f} varios={consulta.data.length > 1} />
      ))}
    </Tela>
  );
}
