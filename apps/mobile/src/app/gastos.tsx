import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import { useCategorias, useExtrato } from '@/api/consultas';
import { Aviso, Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { diaMes, mesAtual, nomeDoMes, somarMeses } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

export default function Gastos() {
  const cores = useCores();
  const [mes, setMes] = useState(mesAtual());
  const extrato = useExtrato(mes);
  const { indice } = useCategorias();

  const e = extrato.data;

  return (
    <Tela rodape={<Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />}>
      <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' }}>
        <Pressable accessibilityRole="button" accessibilityLabel="Mês anterior" onPress={() => setMes(somarMeses(mes, -1))} style={{ padding: 10 }}>
          <Text style={{ fontSize: 22, color: cores.destaque }}>‹</Text>
        </Pressable>
        <Titulo>{nomeDoMes(mes)}</Titulo>
        <Pressable accessibilityRole="button" accessibilityLabel="Próximo mês" onPress={() => setMes(somarMeses(mes, 1))} style={{ padding: 10 }}>
          <Text style={{ fontSize: 22, color: cores.destaque }}>›</Text>
        </Pressable>
      </View>

      {extrato.isPending ? <Carregando /> : null}
      {extrato.isError ? <Aviso>Não foi possível carregar o extrato: {extrato.error.message}</Aviso> : null}

      {e ? (
        <>
          <Cartao>
            <Linha rotulo="Entrou" valor={formatarReais(e.entradas)} cor={cores.verde} />
            <Linha rotulo="Saiu" valor={formatarReais(e.saidas)} cor={cores.vermelho} />
            <Linha rotulo={Number(e.resultado) >= 0 ? 'Sobrou' : 'Faltou'} valor={formatarReais(Math.abs(Number(e.resultado)))} forte />
            <Texto fraco>Pagamento da fatura e transferências entre suas contas não entram nessa conta.</Texto>
          </Cartao>

          {Number(e.pendentes) > 0 ? (
            <Botao titulo={`${e.pendentes} para classificar`} onPress={() => router.push('/classificar')} />
          ) : null}

          {e.saidasPorCategoria.length > 0 ? (
            <Cartao>
              <Texto fraco>Para onde foi</Texto>
              {e.saidasPorCategoria.map((c) => (
                <Linha key={c.categoriaId} rotulo={indice.get(c.categoriaId)?.nome ?? c.categoriaId} valor={formatarReais(c.total)}
                       ponto={indice.get(c.categoriaId)?.cor} />
              ))}
            </Cartao>
          ) : null}

          <Cartao>
            <Texto fraco>Transações</Texto>
            {e.transacoes.length === 0 ? <Texto fraco>Nenhuma transação neste mês.</Texto> : null}
            {e.transacoes.map((t) => {
              const categoria = t.categoriaId ? indice.get(t.categoriaId) : null;
              return (
                <Pressable
                  key={t.id}
                  disabled={!!t.categoriaId}
                  onPress={() => router.push('/classificar')}
                  style={{ flexDirection: 'row', gap: 10, paddingVertical: 8, borderTopWidth: 1, borderTopColor: cores.borda }}>
                  <Text style={{ color: cores.apagado, fontSize: 13, width: 40 }}>{diaMes(t.data)}</Text>
                  <View style={{ flex: 1, gap: 2 }}>
                    <Text style={{ color: cores.texto, fontSize: 14 }} numberOfLines={1}>{t.descricao}</Text>
                    <Text style={{ color: categoria ? categoria.cor : cores.ambar, fontSize: 12, fontWeight: '600' }}>
                      {categoria ? categoria.nome : 'A classificar'}
                    </Text>
                  </View>
                  <Text style={{ color: t.direcao === 'Entrada' ? cores.verde : cores.texto, fontWeight: '600', fontSize: 14 }}>
                    {t.direcao === 'Entrada' ? '+' : '−'} {formatarReais(t.valor)}
                  </Text>
                </Pressable>
              );
            })}
          </Cartao>
        </>
      ) : null}
    </Tela>
  );
}

function Linha({ rotulo, valor, cor, forte, ponto }: { rotulo: string; valor: string; cor?: string; forte?: boolean; ponto?: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8, flexShrink: 1 }}>
        {ponto ? <View style={{ width: 8, height: 8, borderRadius: 4, backgroundColor: ponto }} /> : null}
        <Text style={{ color: cores.texto2, fontSize: 14 }}>{rotulo}</Text>
      </View>
      <Text style={{ color: cor ?? cores.texto, fontSize: forte ? 17 : 14, fontWeight: forte ? '800' : '600' }}>{valor}</Text>
    </View>
  );
}
