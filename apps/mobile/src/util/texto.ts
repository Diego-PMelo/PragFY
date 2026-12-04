/** O número com a palavra no singular ou no plural: "1 mês", "3 meses". */
export const contagem = (n: number | string, um: string, varios: string) => `${n} ${Number(n) === 1 ? um : varios}`;
