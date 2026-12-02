import * as Clipboard from 'expo-clipboard';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Text, View } from 'react-native';

import { useRenegociacao } from '@/api/consultas';
import { Aviso, Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { porcento } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

const PASSOS = [
  ['Onde negociar', 'No app ou na agência do seu banco, em mutirões de renegociação (Procons e Banco Central costumam organizar) ou no consumidor.gov.br.'],
  ['O que pedir', 'Trocar a dívida cara por parcelas fixas com juros menores. Se tiver algum dinheiro, peça desconto para pagar à vista.'],
  ['O que perguntar', 'O CET (custo efetivo total), o valor total que você vai pagar e se pode quitar antes com desconto.'],
  ['Seus direitos', 'O rotativo só pode durar até a fatura seguinte. Juros do rotativo e do parcelamento não passam de 100% da dívida original. Cheque especial: no máximo 8% ao mês.'],
] as const;

export default function Renegociar() {
  const cores = useCores();
  const { id } = useLocalSearchParams<{ id: string }>();
  const r = useRenegociacao(id);
  const [copiado, setCopiado] = useState(false);

  if (r.isPending) return <Carregando />;
  if (r.isError) return <Tela><Aviso>Não foi possível simular: {r.error.message}</Aviso></Tela>;
  const x = r.data;
  const melhor = x.alternativas[0];

  return (
    <Tela rodape={<Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />}>
      <Titulo sub={`${x.divida.nome} · ${formatarReais(x.divida.saldo)}`}>Como renegociar</Titulo>

      <Cartao>
        <Linha rotulo="Sua taxa" valor={`${porcento(x.divida.taxaMensal)} ao mês${x.divida.taxaEstimada ? ' (estimada)' : ''}`} cor={cores.vermelho} />
        {x.medianaDoMercado != null ? <Linha rotulo="Média do mercado" valor={`${porcento(x.medianaDoMercado)} ao mês`} /> : null}
        {x.taxaDoSeuBanco ? <Linha rotulo={`No seu banco (${x.taxaDoSeuBanco.instituicao})`} valor={`${porcento(x.taxaDoSeuBanco.taxaMensal)} ao mês`} /> : null}
        {x.referenciaInicio ? (
          <Texto fraco>Taxas do Banco Central de {x.referenciaInicio.split('-').reverse().join('/')} a {x.referenciaFim?.split('-').reverse().join('/')}.</Texto>
        ) : (
          <Texto fraco>O Banco Central não respondeu agora; as comparações voltam quando ele responder.</Texto>
        )}
      </Cartao>

      {melhor ? (
        <Cartao cor={cores.verde}>
          <Texto fraco>Acordo que cabe no plano</Texto>
          <Text style={{ color: cores.texto, fontSize: 26, fontWeight: '800' }}>
            {melhor.parcelas}× {formatarReais(melhor.valorParcela)}
          </Text>
          <Texto fraco>
            {melhor.nome}: juros de ~{porcento(melhor.taxaMensal)} em vez de ~{porcento(x.divida.taxaMensal)}. Na taxa atual, seriam {melhor.parcelas}× {formatarReais(x.parcelaNaTaxaAtual)}
            {x.economiaComAMelhor ? `: ${formatarReais(x.economiaComAMelhor)} a menos no total.` : '.'}
          </Texto>
        </Cartao>
      ) : null}

      {x.alternativas.map((a) => (
        <Cartao key={a.nome}>
          <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 10 }}>
            <Text style={{ color: cores.texto, fontWeight: '700', flexShrink: 1 }}>{a.nome}</Text>
            <Text style={{ color: cores.texto2 }}>~{porcento(a.taxaMensal)} a.m.</Text>
          </View>
          <Texto fraco>{a.comoPedir}</Texto>
          <Texto fraco>
            {a.parcelas}× {formatarReais(a.valorParcela)} · total {formatarReais(a.totalPago)}
          </Texto>
        </Cartao>
      ))}

      {PASSOS.map(([titulo, texto]) => (
        <Cartao key={titulo}>
          <Text style={{ color: cores.texto, fontWeight: '700' }}>{titulo}</Text>
          <Texto fraco>{texto}</Texto>
        </Cartao>
      ))}

      <Cartao>
        <Text style={{ color: cores.texto, fontWeight: '700' }}>Mensagem pronta</Text>
        <Texto>{x.mensagem}</Texto>
        <Botao
          titulo={copiado ? 'Copiada!' : 'Copiar mensagem'}
          tipo="secundario"
          onPress={async () => {
            await Clipboard.setStringAsync(x.mensagem);
            setCopiado(true);
          }}
        />
      </Cartao>

      <Botao
        titulo="✦ Pergunte à IA sobre esta dívida"
        tipo="secundario"
        onPress={() => router.push({ pathname: '/perguntar', params: { sobre: `${x.divida.nome}, ~${porcento(x.divida.taxaMensal)} ao mês` } })}
      />

      <Aviso>Cuidado com golpes: ninguém &quot;limpa seu nome&quot; cobrando taxa antes. Só pague boletos de acordo gerados no canal oficial do banco.</Aviso>
    </Tela>
  );
}

function Linha({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <Text style={{ color: cores.texto2, fontSize: 14, flexShrink: 1 }}>{rotulo}</Text>
      <Text style={{ color: cor ?? cores.texto, fontSize: 14, fontWeight: '700' }}>{valor}</Text>
    </View>
  );
}
