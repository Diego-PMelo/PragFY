import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useCategorias } from '@/api/categorias';
import { API_URL, type Categoria } from '@/api/client';
import { useCores, type Paleta } from '@/tema/cores';

export default function Inicio() {
  const cores = useCores();
  const s = estilos(cores);
  const { data, isPending, isError, error, refetch } = useCategorias();

  return (
    <SafeAreaView style={s.tela}>
      <ScrollView contentContainerStyle={s.conteudo}>
        <Text style={s.marca}>
          Prag<Text style={{ color: cores.destaque }}>Fy</Text>
        </Text>
        <Text style={s.slogan}>Seu dinheiro, sem mistério</Text>

        <View style={s.cartao}>
          <Text style={s.rotulo}>API</Text>
          {isPending && (
            <View style={s.linha}>
              <ActivityIndicator color={cores.destaque} />
              <Text style={s.texto2}>Conectando a {API_URL}…</Text>
            </View>
          )}
          {isError && (
            <>
              <Text style={[s.status, { color: cores.vermelho }]}>Sem conexão</Text>
              <Text style={s.texto2}>
                {API_URL} · {error.message}
              </Text>
              <Pressable onPress={() => refetch()} style={s.botao}>
                <Text style={s.botaoTexto}>Tentar de novo</Text>
              </Pressable>
            </>
          )}
          {data && (
            <>
              <Text style={[s.status, { color: cores.verde }]}>Conectada</Text>
              <Text style={s.texto2}>{API_URL}</Text>
            </>
          )}
        </View>

        {data && (
          <>
            <Text style={s.secao}>Receitas</Text>
            <View style={s.cartao}>
              <Chips categorias={data.receitas} cores={cores} />
            </View>

            <Text style={s.secao}>Despesas por grupo</Text>
            {data.grupos.map((g) => (
              <View key={g.id} style={[s.cartao, { borderLeftColor: g.cor, borderLeftWidth: 4 }]}>
                <Text style={s.grupo}>{g.nome}</Text>
                <Text style={s.texto2}>{g.descricao}</Text>
                <Chips categorias={g.categorias} cores={cores} />
              </View>
            ))}
          </>
        )}
      </ScrollView>
    </SafeAreaView>
  );
}

function Chips({ categorias, cores }: { categorias: Categoria[]; cores: Paleta }) {
  const s = estilos(cores);
  return (
    <View style={s.chips}>
      {categorias.map((c) => (
        <View key={c.id} style={[s.chip, { borderColor: c.cor }]}>
          <View style={[s.ponto, { backgroundColor: c.cor }]} />
          <Text style={s.chipTexto}>{c.nome}</Text>
        </View>
      ))}
    </View>
  );
}

const estilos = (c: Paleta) =>
  StyleSheet.create({
    tela: { flex: 1, backgroundColor: c.fundo },
    conteudo: { padding: 16, gap: 12, maxWidth: 560, width: '100%', alignSelf: 'center' },
    marca: { fontSize: 32, fontWeight: '800', color: c.texto, marginTop: 8 },
    slogan: { fontSize: 15, color: c.texto2, marginBottom: 8 },
    cartao: {
      backgroundColor: c.cartao,
      borderRadius: 18,
      padding: 16,
      gap: 6,
      borderWidth: 1,
      borderColor: c.borda,
    },
    rotulo: { fontSize: 12, fontWeight: '700', color: c.apagado, textTransform: 'uppercase', letterSpacing: 1 },
    status: { fontSize: 18, fontWeight: '700' },
    linha: { flexDirection: 'row', alignItems: 'center', gap: 8 },
    texto2: { fontSize: 14, color: c.texto2 },
    secao: { fontSize: 17, fontWeight: '700', color: c.texto, marginTop: 8 },
    grupo: { fontSize: 16, fontWeight: '700', color: c.texto },
    chips: { flexDirection: 'row', flexWrap: 'wrap', gap: 8, marginTop: 6 },
    chip: {
      flexDirection: 'row',
      alignItems: 'center',
      gap: 6,
      paddingVertical: 6,
      paddingHorizontal: 10,
      borderRadius: 999,
      borderWidth: 1,
      backgroundColor: c.elevado,
    },
    ponto: { width: 8, height: 8, borderRadius: 4 },
    chipTexto: { fontSize: 13, color: c.texto },
    botao: {
      alignSelf: 'flex-start',
      marginTop: 6,
      backgroundColor: c.destaque,
      paddingVertical: 8,
      paddingHorizontal: 14,
      borderRadius: 10,
    },
    botaoTexto: { color: '#fff', fontWeight: '700' },
  });
