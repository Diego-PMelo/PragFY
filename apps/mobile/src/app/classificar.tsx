import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { Switch, Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao, type CategoriaInfo, type Transacao } from '@/api/client';
import { recarregarDadosBancarios, useCategorias, useIA, usePendentes } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { Icone } from '@/componentes/icone';
import { Aviso, Botao, Carregando, Cartao, Chips, Pergunta, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaPorExtenso } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

/** "A classificar": toda transação precisa de categoria; o que o PragFy não reconheceu vem para cá. */
export default function Classificar() {
  const pendentes = usePendentes();
  const catalogo = useCategorias();
  const ia = useIA();
  const qc = useQueryClient();
  const [aviso, setAviso] = useState<string | null>(null);
  const pediuSugestoes = useRef(false);

  // Pendentes que ainda não têm sugestão: pede à IA uma vez ao abrir a tela
  const semSugestao = pendentes.data?.some((t) => !t.sugestaoCategoriaId) ?? false;
  useEffect(() => {
    if (!ia.ligada || !semSugestao || pediuSugestoes.current) return;
    pediuSugestoes.current = true;
    api.POST('/api/transacoes/pendentes/sugerir').then(() => qc.invalidateQueries({ queryKey: ['pendentes'] }));
  }, [ia.ligada, semSugestao, qc]);

  if (pendentes.isPending || catalogo.isPending) return <Carregando />;
  const total = pendentes.data?.length ?? 0;

  return (
    <Tela>
      <Cabecalho
        voltar
        titulo="A classificar"
        sub={total === 0 ? 'Nada pendente' : `${total} ${total === 1 ? 'transação' : 'transações'} sem categoria`}
      />
      <Texto fraco>
        Todo gasto e toda receita precisam de categoria para a análise funcionar.{ia.ligada ? ' A IA sugere; você confirma.' : ''}
      </Texto>
      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {total === 0 ? <Aviso tipo="info">Pronto! Tudo classificado.</Aviso> : null}
      {pendentes.data?.map((t) => (
        <ItemPendente
          key={t.id}
          transacao={t}
          catalogo={catalogo.data!}
          mostrarSugestao={ia.ligada}
          aoClassificar={async (outras) => {
            setAviso(outras > 0 ? `Classificada, e mais ${outras} com a mesma descrição.` : 'Classificada.');
            await recarregarDadosBancarios(qc);
          }}
        />
      ))}
    </Tela>
  );
}

function ItemPendente({
  transacao: t,
  catalogo,
  mostrarSugestao,
  aoClassificar,
}: {
  transacao: Transacao;
  catalogo: NonNullable<ReturnType<typeof useCategorias>['data']>;
  /** Com a IA desligada, a sugestão que ela já tinha feito não aparece. */
  mostrarSugestao: boolean;
  aoClassificar: (outras: number) => Promise<void>;
}) {
  const cores = useCores();
  const [aberto, setAberto] = useState(false);
  const [lembrar, setLembrar] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const entrada = t.direcao === 'Entrada';
  const sugestao = mostrarSugestao ? t.sugestaoCategoriaId : null;

  // Entrada: receitas ou transferências. Saída: despesas (por grupo) ou transferências.
  const secoes: { titulo: string; categorias: CategoriaInfo[] }[] = entrada
    ? [{ titulo: 'Receita', categorias: catalogo.receitas }]
    : catalogo.grupos.map((g) => ({ titulo: g.nome, categorias: g.categorias }));
  secoes.push({ titulo: 'Só mudou de lugar (não é receita nem gasto)', categorias: catalogo.transferencias });

  const nomeDaCategoria = (id: string) =>
    [...catalogo.receitas, ...catalogo.transferencias, ...catalogo.grupos.flatMap((g) => g.categorias)].find((c) => c.id === id)?.nome ?? id;

  const escolher = async (categoriaId: string) => {
    setErro(null);
    const { data, error, response } = await api.PUT('/api/transacoes/{id}/categoria', {
      params: { path: { id: t.id } },
      body: { categoriaId, lembrar },
    });
    if (!response.ok || !data) {
      setErro(Object.values(errosDeValidacao(error)).flat()[0] ?? detalheDoProblema(error) ?? `Erro ${response.status}`);
      return;
    }
    await aoClassificar(Number(data.outrasClassificadas));
  };

  return (
    <Cartao>
      <View style={{ gap: 4 }}>
        <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'flex-start', gap: 10 }}>
          <Text style={[fonte('700'), { color: cores.texto, fontSize: 14, letterSpacing: 0.6, flexShrink: 1, textTransform: 'uppercase' }]}>{t.descricao}</Text>
          <Text style={[fonte('700'), { color: entrada ? cores.verde : cores.texto, fontSize: 17 }]}>
            {entrada ? '+' : '−'} {formatarReais(t.valor)}
          </Text>
        </View>
        <Text style={[fonte(), { color: cores.apagado, fontSize: 13 }]}>
          {diaPorExtenso(t.data)} · {t.conta} · {entrada ? 'entrada' : 'saída'}
          {t.categoriaAgregador ? ` · banco diz: ${t.categoriaAgregador}` : ''}
        </Text>
      </View>

      {sugestao && !aberto ? (
        <View style={{ flexDirection: 'row', gap: 10, backgroundColor: cores.violetaSuave, borderRadius: 14, padding: 12 }}>
          <Icone nome="sparkles" cor={cores.violetaTexto} tamanho={16} />
          <Text style={[fonte(), { flex: 1, color: cores.texto, fontSize: 14, lineHeight: 20 }]}>
            Parece <Text style={fonte('700')}>{nomeDaCategoria(sugestao)}</Text>. {t.sugestaoPorque}
          </Text>
        </View>
      ) : null}

      {!aberto ? (
        <View style={{ flexDirection: 'row', gap: 10 }}>
          {sugestao ? (
            <View style={{ flex: 1 }}>
              <Botao titulo={`Sim, é ${nomeDaCategoria(sugestao)}`} onPress={() => escolher(sugestao)} />
            </View>
          ) : null}
          <View style={{ flex: 1 }}>
            <Botao
              titulo={sugestao ? 'Escolher outra' : entrada ? 'O que é essa entrada?' : 'O que foi esse gasto?'}
              tipo={sugestao ? 'secundario' : 'suave'}
              onPress={() => setAberto(true)}
            />
          </View>
        </View>
      ) : (
        <>
          {secoes.map((s) => (
            <View key={s.titulo} style={{ gap: 6 }}>
              <Pergunta>{s.titulo}</Pergunta>
              <Chips opcoes={s.categorias.map((c) => ({ id: c.id, rotulo: c.nome }))} valor="" onChange={escolher} />
            </View>
          ))}
          <Botao titulo="Fechar" tipo="secundario" onPress={() => setAberto(false)} />
        </>
      )}

      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, marginTop: 2 }}>
        <Switch
          value={lembrar}
          onValueChange={setLembrar}
          trackColor={{ false: 'rgba(122, 119, 154, 0.35)', true: cores.destaqueForte }}
          thumbColor="#fff"
          accessibilityLabel="Lembrar para as próximas com esta descrição"
        />
        <Text style={[fonte(), { flex: 1, color: cores.apagado, fontSize: 13 }]}>Lembrar para as próximas com esta descrição</Text>
      </View>
      {erro ? <Aviso>{erro}</Aviso> : null}
    </Cartao>
  );
}
