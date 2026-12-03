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
import { diaMes, diaPorExtenso } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

/** Pendentes com a mesma descrição e o mesmo sentido: o usuário decide uma vez pelo grupo todo. */
type Grupo = { chave: string; transacoes: Transacao[] };

/** Agrupa por descrição e sentido, os grupos maiores primeiro. A API devolve as mais recentes primeiro, e cada grupo mantém essa ordem. */
function agrupar(pendentes: Transacao[]): Grupo[] {
  const grupos = new Map<string, Grupo>();
  for (const t of pendentes) {
    const chave = `${t.direcao}|${t.chaveDescricao ?? t.id}`;
    const grupo = grupos.get(chave) ?? { chave, transacoes: [] };
    grupo.transacoes.push(t);
    grupos.set(chave, grupo);
  }
  const soma = (g: Grupo) => g.transacoes.reduce((total, t) => total + Number(t.valor), 0);
  return [...grupos.values()].sort((a, b) => b.transacoes.length - a.transacoes.length || soma(b) - soma(a));
}

/**
 * "A classificar": toda transação precisa de categoria. O PragFy classifica sozinho o que reconhece
 * (operações do banco, estabelecimentos, categoria do banco); o que sobra, quase sempre Pix para pessoas, vem para cá.
 */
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
  const grupos = agrupar(pendentes.data ?? []);
  const sub =
    total === 0
      ? 'Nada pendente'
      : `${total} ${total === 1 ? 'transação' : 'transações'} sem categoria` +
        (grupos.length < total ? ` · ${grupos.length} ${grupos.length === 1 ? 'descrição' : 'descrições'}` : '');

  return (
    <Tela>
      <Cabecalho
        voltar
        titulo="A classificar"
        sub={sub}
      />
      <Texto fraco>
        O PragFy já classificou o que reconheceu. Sobrou o que só você sabe, como Pix para pessoas: classifique uma vez e as iguais vão
        junto.{ia.ligada ? ' A IA sugere; você confirma.' : ''}
      </Texto>
      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {total === 0 ? <Aviso tipo="info">Pronto! Tudo classificado.</Aviso> : null}
      {grupos.map((g) => (
        <ItemPendente
          key={g.chave}
          grupo={g}
          catalogo={catalogo.data!}
          mostrarSugestao={ia.ligada}
          aoClassificar={async (quantas) => {
            setAviso(quantas > 1 ? `${quantas} transações classificadas.` : 'Classificada.');
            await recarregarDadosBancarios(qc);
          }}
        />
      ))}
    </Tela>
  );
}

function ItemPendente({
  grupo,
  catalogo,
  mostrarSugestao,
  aoClassificar,
}: {
  grupo: Grupo;
  catalogo: NonNullable<ReturnType<typeof useCategorias>['data']>;
  /** Com a IA desligada, a sugestão que ela já tinha feito não aparece. */
  mostrarSugestao: boolean;
  /** Recebe quantas transações foram classificadas. */
  aoClassificar: (quantas: number) => Promise<void>;
}) {
  const t = grupo.transacoes[0];
  const quantas = grupo.transacoes.length;
  const total = grupo.transacoes.reduce((soma, x) => soma + Number(x.valor), 0);
  const cores = useCores();
  const [aberto, setAberto] = useState(false);
  const [lembrar, setLembrar] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const entrada = t.direcao === 'Entrada';
  const sugestao = mostrarSugestao ? (grupo.transacoes.find((x) => x.sugestaoCategoriaId)?.sugestaoCategoriaId ?? null) : null;
  const porque = grupo.transacoes.find((x) => x.sugestaoCategoriaId === sugestao)?.sugestaoPorque;

  // Entrada: receitas ou transferências. Saída: despesas (por grupo) ou transferências.
  const secoes: { titulo: string; categorias: CategoriaInfo[] }[] = entrada
    ? [{ titulo: 'Receita', categorias: catalogo.receitas }]
    : catalogo.grupos.map((g) => ({ titulo: g.nome, categorias: g.categorias }));
  secoes.push({ titulo: 'Só mudou de lugar (não é receita nem gasto)', categorias: catalogo.transferencias });

  const nomeDaCategoria = (id: string) =>
    [...catalogo.receitas, ...catalogo.transferencias, ...catalogo.grupos.flatMap((g) => g.categorias)].find((c) => c.id === id)?.nome ?? id;

  // Com "lembrar", a API cria a regra e já aplica nas outras do grupo; sem, classifica uma por uma
  const escolher = async (categoriaId: string) => {
    setErro(null);
    let classificadas = 0;
    for (const x of lembrar ? [t] : grupo.transacoes) {
      const { data, error, response } = await api.PUT('/api/transacoes/{id}/categoria', {
        params: { path: { id: x.id } },
        body: { categoriaId, lembrar },
      });
      if (!response.ok || !data) {
        setErro(Object.values(errosDeValidacao(error)).flat()[0] ?? detalheDoProblema(error) ?? `Erro ${response.status}`);
        if (classificadas > 0) await aoClassificar(classificadas);
        return;
      }
      classificadas += 1 + Number(data.outrasClassificadas);
    }
    await aoClassificar(classificadas);
  };

  return (
    <Cartao>
      <View style={{ gap: 4 }}>
        <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'flex-start', gap: 10 }}>
          <Text style={[fonte('700'), { color: cores.texto, fontSize: 14, letterSpacing: 0.6, flexShrink: 1, textTransform: 'uppercase' }]}>{t.descricao}</Text>
          <Text style={[fonte('700'), { color: entrada ? cores.verde : cores.texto, fontSize: 17 }]}>
            {entrada ? '+' : '−'} {formatarReais(total)}
          </Text>
        </View>
        <Text style={[fonte(), { color: cores.apagado, fontSize: 13 }]}>
          {quantas > 1 ? `${quantas} ${entrada ? 'entradas' : 'saídas'} · a última em ${diaMes(t.data)}` : `${diaPorExtenso(t.data)} · ${entrada ? 'entrada' : 'saída'}`}
          {' · '}
          {t.conta}
          {t.categoriaAgregador ? ` · banco diz: ${t.categoriaAgregador}` : ''}
        </Text>
      </View>

      {sugestao && !aberto ? (
        <View style={{ flexDirection: 'row', gap: 10, backgroundColor: cores.violetaSuave, borderRadius: 14, padding: 12 }}>
          <Icone nome="sparkles" cor={cores.violetaTexto} tamanho={16} />
          <Text style={[fonte(), { flex: 1, color: cores.texto, fontSize: 14, lineHeight: 20 }]}>
            Parece <Text style={fonte('700')}>{nomeDaCategoria(sugestao)}</Text>. {porque}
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
              titulo={sugestao ? 'Escolher outra' : entrada ? (quantas > 1 ? 'O que são essas entradas?' : 'O que é essa entrada?') : quantas > 1 ? 'O que foram esses gastos?' : 'O que foi esse gasto?'}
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
        <Text style={[fonte(), { flex: 1, color: cores.apagado, fontSize: 13 }]}>
          {quantas > 1 ? `Vale para as ${quantas}. ` : ''}Lembrar para as próximas com esta descrição
        </Text>
      </View>
      {erro ? <Aviso>{erro}</Aviso> : null}
    </Cartao>
  );
}
