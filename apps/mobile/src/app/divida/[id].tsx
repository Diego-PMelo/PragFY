import { router, useLocalSearchParams } from 'expo-router';
import { Pressable, Text, View } from 'react-native';

import { useDivida } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { NOME_DO_TIPO } from '@/componentes/dinheiro';
import { Icone } from '@/componentes/icone';
import { Aviso, Carregando, Cartao, Progresso, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaMes, nomeDoMes, porcento } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

/** "2026-06-01" → "01/06/2026". */
const dataCompleta = (data: string) => data.split('-').reverse().join('/');

/** Um empréstimo em detalhe: quantas parcelas faltam e de quanto, o que falta pagar, o contrato e as parcelas pagas no extrato. */
export default function DetalheDaDivida() {
  const c = useCores();
  const { id } = useLocalSearchParams<{ id: string }>();
  const consulta = useDivida(id);

  if (consulta.isPending) return <Carregando />;
  if (consulta.isError)
    return (
      <Tela>
        <Cabecalho voltar titulo="Dívida" />
        <Aviso>Não foi possível carregar a dívida: {consulta.error.message}</Aviso>
      </Tela>
    );

  const d = consulta.data;
  const parcela = d.parcelaMensal != null ? Number(d.parcelaMensal) : null;
  const restantes = d.parcelasRestantes != null ? Number(d.parcelasRestantes) : null;
  const total = d.parcelasTotal != null ? Number(d.parcelasTotal) : null;
  const pagas = d.parcelasPagas != null ? Number(d.parcelasPagas) : total != null && restantes != null ? total - restantes : null;
  const linha = (rotulo: string, valor: string) => (
    <View style={{ flexDirection: 'row', gap: 10 }}>
      <Text style={[fonte(), { flex: 1, color: c.texto2, fontSize: 14 }]}>{rotulo}</Text>
      <Text style={[fonte('600'), { color: c.texto, fontSize: 14 }]}>{valor}</Text>
    </View>
  );

  return (
    <Tela>
      <Cabecalho voltar titulo={d.nome || NOME_DO_TIPO[d.tipo] || 'Dívida'} sub={`${NOME_DO_TIPO[d.tipo] ?? 'Dívida'} · ${d.banco}`} />

      <Cartao>
        <Text style={[fonte(), { color: c.texto2, fontSize: 13.5 }]}>Saldo devedor</Text>
        <Text style={[fonte('800'), { color: c.vermelho, fontSize: 28, letterSpacing: -0.4 }]}>{formatarReais(d.saldo)}</Text>
        {d.faltaPagar != null && Number(d.faltaPagar) > Number(d.saldo) + 1 ? (
          <Texto fraco>Pagando as parcelas até o fim, saem {formatarReais(d.faltaPagar)}: a diferença são os juros que ainda vão correr.</Texto>
        ) : null}
      </Cartao>

      <Cartao>
        <Text style={[fonte('700'), { color: c.texto, fontSize: 15 }]}>Parcelas</Text>
        {restantes != null && parcela != null ? (
          <>
            <Text style={[fonte('600'), { color: c.texto, fontSize: 17 }]}>
              {restantes === 0
                ? 'Nenhuma parcela a pagar'
                : `Faltam ${restantes}${total ? ` de ${total}` : ''} · ${formatarReais(parcela)} por mês`}
            </Text>
            {total && pagas != null ? <Progresso atual={pagas} total={total} /> : null}
            {d.faltaPagar != null ? linha('Falta pagar', `${restantes} × ${formatarReais(parcela)} = ${formatarReais(d.faltaPagar)}`) : null}
            {d.terminaEm ? linha('Última parcela', nomeDoMes(d.terminaEm.slice(0, 7))) : null}
            {pagas != null && !total ? linha('Já pagas', String(pagas)) : null}
          </>
        ) : (
          <Texto fraco>O banco não informou as parcelas desta dívida.</Texto>
        )}
      </Cartao>

      {d.dataContratacao || d.valorContratado != null || d.taxaMensal != null ? (
        <Cartao>
          <Text style={[fonte('700'), { color: c.texto, fontSize: 15 }]}>Contrato</Text>
          {d.dataContratacao ? linha('Contratado em', dataCompleta(d.dataContratacao)) : null}
          {d.valorContratado != null ? linha('Valor contratado', formatarReais(d.valorContratado)) : null}
          {d.taxaMensal != null ? linha('Juros', `${porcento(d.taxaMensal)} ao mês`) : null}
        </Cartao>
      ) : null}

      {parcela != null ? (
        <Cartao>
          <Text style={[fonte('700'), { color: c.texto, fontSize: 15 }]}>Parcelas pagas no extrato</Text>
          {d.parcelasPagasNoExtrato.length === 0 ? (
            <Texto fraco>Nenhum débito de {formatarReais(parcela)} em “Parcelas de dívidas” nos meses que o PragFy já leu.</Texto>
          ) : (
            d.parcelasPagasNoExtrato.map((t) => (
              <Pressable
                key={t.transacaoId}
                accessibilityRole="button"
                accessibilityLabel={`${t.descricao}, ${diaMes(t.data)}, ${formatarReais(t.valor)}`}
                onPress={() => router.push({ pathname: '/transacao/[id]', params: { id: t.transacaoId } })}
                style={({ pressed }) => ({ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 2, opacity: pressed ? 0.6 : 1 })}>
                <Text style={[fonte(), { width: 48, color: c.apagado, fontSize: 13 }]}>{diaMes(t.data)}</Text>
                <Text style={[fonte(), { flex: 1, color: c.texto, fontSize: 14 }]} numberOfLines={1}>
                  {t.descricao}
                </Text>
                <Text style={[fonte('600'), { color: c.texto, fontSize: 14 }]}>{formatarReais(t.valor)}</Text>
                <Icone nome="chevron-forward" cor={c.apagado} tamanho={14} />
              </Pressable>
            ))
          )}
          {d.podeMisturar ? (
            <Aviso tipo="info">Outra dívida tem parcela parecida: esta lista pode ter parcelas dela.</Aviso>
          ) : null}
        </Cartao>
      ) : null}
    </Tela>
  );
}
