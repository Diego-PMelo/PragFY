import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Pressable, Switch, Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao } from '@/api/client';
import { recarregarDadosBancarios, useCategorias, useTransacao } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { secoesDaCategoria } from '@/componentes/categorias';
import { FolhaNovaCategoria, type FolhaDeCategoria } from '@/componentes/nova-categoria';
import { Icone, corSuave, iconeDaCategoria } from '@/componentes/icone';
import { Aviso, Carregando, Cartao, Chips, Pergunta, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaPorExtenso } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

/**
 * Trocar a categoria de uma transação já classificada (pelo PragFy, por uma regra ou pelo próprio usuário).
 * Com "lembrar", vale para todas com a mesma descrição, inclusive as próximas.
 * O "+" no fim de cada seção cria uma categoria nova ali (e já usa nesta transação); segurar uma criada pelo usuário edita ou apaga.
 */
export default function TrocarCategoria() {
  const cores = useCores();
  const qc = useQueryClient();
  const { id } = useLocalSearchParams<{ id: string }>();
  const detalhe = useTransacao(id);
  const catalogo = useCategorias();
  const [lembrar, setLembrar] = useState(true);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [folha, setFolha] = useState<FolhaDeCategoria | null>(null);

  if (detalhe.isPending || catalogo.isPending) return <Carregando />;
  if (detalhe.isError || !catalogo.data)
    return (
      <Tela>
        <Cabecalho voltar titulo="Categoria" />
        <Aviso>Não foi possível carregar a transação: {detalhe.error?.message ?? catalogo.error?.message}</Aviso>
      </Tela>
    );

  const t = detalhe.data.transacao;
  const iguais = Number(detalhe.data.iguais);
  const entrada = t.direcao === 'Entrada';
  const atual = t.categoriaId ? catalogo.indice.get(t.categoriaId) : null;
  const corIcone = atual?.cor ?? cores.ambar;

  // No débito o dinheiro saiu da conta na hora: Outros vira "Transações · Débito"
  const debito = t.meioDePagamento === 'DEBITO';

  const escolher = async (categoriaId: string) => {
    if (salvando || categoriaId === t.categoriaId) return;
    setErro(null);
    setSalvando(true);
    const { data, error, response } = await api.PUT('/api/transacoes/{id}/categoria', {
      params: { path: { id: t.id } },
      body: { categoriaId, lembrar },
    });
    setSalvando(false);
    if (!response.ok || !data) {
      setErro(Object.values(errosDeValidacao(error)).flat()[0] ?? detalheDoProblema(error) ?? `Erro ${response.status}`);
      return;
    }
    await recarregarDadosBancarios(qc);
    if (router.canGoBack()) router.back();
    else router.replace('/gastos');
  };

  return (
    <Tela>
      <Cabecalho voltar titulo="Categoria" sub="Toque em outra para trocar" />

      <Cartao>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12 }}>
          <View style={{ width: 42, height: 42, borderRadius: 12, backgroundColor: corSuave(corIcone), alignItems: 'center', justifyContent: 'center' }}>
            <Icone nome={atual ? iconeDaCategoria(atual.icone) : 'help-circle-outline'} cor={corIcone} tamanho={20} />
          </View>
          <View style={{ flex: 1, gap: 2 }}>
            <Text style={[fonte('600'), { color: cores.texto, fontSize: 15 }]}>{t.descricao}</Text>
            <Text style={[fonte(), { color: cores.apagado, fontSize: 12.5 }]}>
              {diaPorExtenso(t.data)} · {t.conta}
            </Text>
          </View>
          <Text style={[fonte('700'), { color: entrada ? cores.verde : cores.texto, fontSize: 15 }]}>
            {entrada ? '+' : '−'} {formatarReais(t.valor)}
          </Text>
        </View>
        <Texto fraco>
          Agora: {atual?.nome ?? 'sem categoria'}
          {t.origemCategoria === 'Agregador' ? ' (o PragFy reconheceu sozinho)' : t.origemCategoria === 'Regra' ? ' (pela sua regra)' : ''}
        </Texto>
        {atual?.propria ? (
          <Pressable accessibilityRole="button" onPress={() => setFolha({ modo: 'editar', categoria: atual })} hitSlop={6} style={{ alignSelf: 'flex-start' }}>
            <Text style={[fonte('600'), { color: cores.link, fontSize: 13.5 }]}>Editar ou apagar “{atual.nome}”</Text>
          </Pressable>
        ) : null}
      </Cartao>

      <Cartao>
        {secoesDaCategoria(catalogo.data, entrada, debito).map((s) => (
          <View key={s.titulo} style={{ gap: 6 }}>
            <Pergunta>{s.titulo}</Pergunta>
            <Chips
              opcoes={s.categorias.map((c) => ({ id: c.id, rotulo: c.nome, editavel: c.propria, cor: c.cor }))}
              valor={t.categoriaId ?? ''}
              onChange={escolher}
              onLongPress={(id) => {
                const categoria = catalogo.indice.get(id);
                if (categoria) setFolha({ modo: 'editar', categoria });
              }}
              adicionar={s.grupoId ? { rotulo: `Criar categoria em ${s.titulo}`, onPress: () => setFolha({ modo: 'nova', grupoId: s.grupoId!, secao: s.titulo }) } : undefined}
            />
          </View>
        ))}
        {catalogo.data.grupos.some((g) => g.categorias.some((c) => c.propria)) || catalogo.data.receitas.some((c) => c.propria) ? (
          <Texto fraco>Segure uma categoria criada por você para editar ou apagar.</Texto>
        ) : null}

        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, marginTop: 2 }}>
          <Switch
            value={lembrar}
            onValueChange={setLembrar}
            trackColor={{ false: 'rgba(122, 119, 154, 0.35)', true: cores.destaqueForte }}
            thumbColor="#fff"
            accessibilityLabel="Lembrar para as outras com esta descrição"
          />
          <Text style={[fonte(), { flex: 1, color: cores.apagado, fontSize: 13 }]}>
            {iguais > 1
              ? `Vale também para as outras ${iguais} com esta descrição e para as próximas`
              : iguais === 1
                ? 'Vale também para a outra com esta descrição e para as próximas'
                : 'Lembrar para as próximas com esta descrição'}
          </Text>
        </View>
        {erro ? <Aviso>{erro}</Aviso> : null}
      </Cartao>

      {t.natureza ? <NaturezaDaTransacao id={t.id} natureza={t.natureza} escolha={detalhe.data.escolha} /> : null}

      <FolhaNovaCategoria folha={folha} onFechar={() => setFolha(null)} onCriada={(c) => escolher(c.id)} />
    </Tela>
  );
}

const NOMES_NATUREZA: Record<string, string> = {
  Fixo: 'todo mês',
  Variavel: 'varia de mês para mês',
  ForaDoPadrao: 'fora do normal',
  RendaExtra: 'renda extra',
};

/**
 * Como a transação conta no "mês normal" do plano: todo mês, varia, ou só desta vez. Fica recolhido:
 * o PragFy decide sozinho, e o usuário só abre para corrigir.
 * Todo mês e varia valem para o grupo (mesma descrição, ou a mesma pessoa no Pix); "só desta vez", só para esta.
 */
function NaturezaDaTransacao({ id, natureza, escolha }: { id: string; natureza: string; escolha: string }) {
  const cores = useCores();
  const qc = useQueryClient();
  const [aberto, setAberto] = useState(false);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  if (natureza === 'RendaExtra')
    return <Texto fraco>É renda extra (13º, férias, saque-aniversário do FGTS): conta no mês em que caiu, mas não no mês normal do plano.</Texto>;

  const escolher = async (nova: string) => {
    if (salvando || nova === escolha) return;
    setErro(null);
    setSalvando(true);
    const { error, response } = await api.PUT('/api/transacoes/{id}/natureza', {
      params: { path: { id } },
      body: { natureza: nova as 'Automatico' | 'Fixo' | 'Variavel' | 'SoDestaVez' },
    });
    setSalvando(false);
    if (!response.ok) {
      setErro(detalheDoProblema(error) ?? `Erro ${response.status}`);
      return;
    }
    await recarregarDadosBancarios(qc);
  };

  return (
    <Cartao>
      <Pressable
        accessibilityRole="button"
        accessibilityState={{ expanded: aberto }}
        onPress={() => setAberto((v) => !v)}
        style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
        <Text style={[fonte(), { flex: 1, color: cores.texto2, fontSize: 13.5 }]}>
          No plano, conta como <Text style={fonte('600')}>{NOMES_NATUREZA[natureza] ?? natureza}</Text>
          {escolha === 'Automatico' ? '' : ' (você escolheu)'}
        </Text>
        <Text style={[fonte('600'), { color: cores.link, fontSize: 13.5 }]}>{aberto ? 'Fechar' : 'Ajustar'}</Text>
      </Pressable>
      {aberto ? (
        <>
      <Chips
        opcoes={[
          { id: 'Automatico', rotulo: 'O PragFy decide' },
          { id: 'Fixo', rotulo: 'Todo mês' },
          { id: 'Variavel', rotulo: 'Varia' },
          { id: 'SoDestaVez', rotulo: 'Só desta vez' },
        ]}
        valor={escolha}
        onChange={escolher}
      />
      <Texto fraco>“Todo mês” e “Varia” valem para todas com esta descrição (ou com esta pessoa, no Pix). “Só desta vez” vale só para esta.</Texto>
      {erro ? <Aviso>{erro}</Aviso> : null}
        </>
      ) : null}
    </Cartao>
  );
}
