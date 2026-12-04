import * as Clipboard from 'expo-clipboard';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Text, View } from 'react-native';

import { useIA, useRenegociacao } from '@/api/consultas';
import { AvisoPendente, Cabecalho, CartaoDestaque, ItemAcao, LinhaDeLista } from '@/componentes/blocos';
import { Aviso, Botao, Carregando, Cartao, Grupo, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { porcento } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

const PASSOS = [
  ['Onde negociar', 'No app ou na agência do seu banco, em mutirões de renegociação (Procons e Banco Central costumam organizar) ou no consumidor.gov.br.'],
  ['O que pedir', 'Trocar a dívida cara por parcelas fixas com juros menores. Se tiver algum dinheiro, peça desconto para pagar à vista.'],
  ['O que perguntar', 'O CET (custo efetivo total), o valor total que você vai pagar e se pode quitar antes com desconto.'],
  ['Seus direitos', 'O rotativo só pode durar até a fatura seguinte. Juros do rotativo e do parcelamento não passam de 100% da dívida original. Cheque especial: no máximo 8% ao mês.'],
] as const;

const ICONES_PASSOS = ['location-outline', 'swap-horizontal-outline', 'help-circle-outline', 'shield-checkmark-outline'] as const;

export default function Renegociar() {
  const cores = useCores();
  const { id } = useLocalSearchParams<{ id: string }>();
  const r = useRenegociacao(id);
  const ia = useIA();
  const [copiado, setCopiado] = useState(false);

  if (r.isPending) return <Carregando />;
  if (r.isError)
    return (
      <Tela>
        <Cabecalho voltar titulo="Como renegociar" />
        <Aviso>Não foi possível simular: {r.error.message}</Aviso>
      </Tela>
    );
  const x = r.data;
  const melhor = x.alternativas[0];

  return (
    <Tela>
      <Cabecalho voltar titulo="Como renegociar" sub={`${x.divida.nome} · ${formatarReais(x.divida.saldo)}`} />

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
        <CartaoDestaque
          degrade="verde"
          rotulo="Acordo que cabe no plano"
          valor={`${melhor.parcelas}× ${formatarReais(melhor.valorParcela)}`}
          nota={`${melhor.nome}: juros de ~${porcento(melhor.taxaMensal)} em vez de ~${porcento(x.divida.taxaMensal)}. Na taxa atual, seriam ${melhor.parcelas}× ${formatarReais(x.parcelaNaTaxaAtual)}${x.economiaComAMelhor ? `: ${formatarReais(x.economiaComAMelhor)} a menos no total.` : '.'}`}
        />
      ) : null}

      <Grupo titulo="Opções para pedir" recuo={14}>
        {x.alternativas.map((a) => (
          <View key={a.nome} style={{ paddingVertical: 12, paddingHorizontal: 14, gap: 3 }}>
            <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 10 }}>
              <Text style={[fonte('600'), { color: cores.texto, fontSize: 14.5, flexShrink: 1 }]}>{a.nome}</Text>
              <Text style={[fonte('600'), { color: cores.texto2, fontSize: 13.5 }]}>~{porcento(a.taxaMensal)} a.m.</Text>
            </View>
            <Text style={[fonte(), { color: cores.apagado, fontSize: 13, lineHeight: 18 }]}>{a.comoPedir}</Text>
            <Text style={[fonte('600'), { color: cores.texto, fontSize: 13 }]}>
              {a.parcelas}× {formatarReais(a.valorParcela)} · total {formatarReais(a.totalPago)}
            </Text>
          </View>
        ))}
      </Grupo>

      <Grupo titulo="Passo a passo">
        {PASSOS.map(([titulo, texto], i) => (
          <LinhaDeLista key={titulo} icone={ICONES_PASSOS[i]} tom="azul" titulo={titulo} texto={texto} />
        ))}
      </Grupo>

      <Cartao>
        <Text style={{ ...fonte(), color: cores.texto, ...fonte('700') }}>Mensagem pronta</Text>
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

      {ia.ligada ? (
        <ItemAcao
          ia
          icone="chatbubbles-outline"
          tom="violeta"
          titulo="Pergunte à IA sobre esta dívida"
          texto="Tire dúvidas antes de falar com o banco"
          onPress={() => router.push({ pathname: '/perguntar', params: { sobre: `${x.divida.nome}, ~${porcento(x.divida.taxaMensal)} ao mês` } })}
        />
      ) : null}

      <AvisoPendente
        tom="vermelho"
        icone="shield-checkmark-outline"
        titulo="Cuidado com golpes"
        texto="Ninguém “limpa seu nome” cobrando taxa antes. Só pague boletos de acordo gerados no canal oficial do banco."
      />
    </Tela>
  );
}

function Linha({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <Text style={{ ...fonte(), color: cores.texto2, fontSize: 14, flexShrink: 1 }}>{rotulo}</Text>
      <Text style={{ ...fonte(), color: cor ?? cores.texto, fontSize: 14, ...fonte('700') }}>{valor}</Text>
    </View>
  );
}
