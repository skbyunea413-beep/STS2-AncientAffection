const fs = require("fs");
const path = require("path");

const root = path.resolve(__dirname, "..");
const locRoot = path.join(root, "src", "AncientAffection", "localization");
const outDir = path.join(locRoot, "jpn");

const engAncients = readJson(path.join(locRoot, "eng", "ancients.json"));
const engRelics = readJson(path.join(locRoot, "eng", "relics.json"));
const codexRef = readJson(path.join(root, "workshop", "jpn_codex_name_reference.json"));

const ancientNames = {
  NEOW: "ネオー",
  OROBAS: "オロバス",
  NONUPEIPE: "ノヌペイペ",
  PAEL: "パエル",
  DARV: "ダーヴ",
  TEZCATARA: "テスカタラ",
  VAKUU: "ヴァクー",
  TANX: "タンクス",
};

const bondTitles = {
  NEOW: "好意を示す。",
  OROBAS: "食べ物を差し出す。",
  NONUPEIPE: "髪を褒める。",
  PAEL: "姿を褒める。",
  DARV: "コレクションを褒める。",
  TEZCATARA: "姿を褒める。",
  VAKUU: "軽蔑する。",
  TANX: "タンクスに挑む。",
};

const bondDone = {
  NEOW: "ネオーは明らかに動揺している。",
  OROBAS: "オロバスは食べ物を一口でたいらげた。",
  NONUPEIPE: "ノヌペイペは満足げに微笑み、髪をなでた。",
  PAEL: "パエルはその褒め言葉を反芻するように身じろぎした。",
  DARV: "ダーヴは宝物に囲まれて誇らしげに笑った。",
  TEZCATARA: "テスカタラは老いた手で顔を隠した。",
  VAKUU: "ヴァクーはくしゃくしゃの契約書を胸に抱えた。",
  TANX: "タンクスは武器の山の上で笑い、構えを取り直した。",
};

const relicJapaneseByClass = new Map();
for (const relic of codexRef.relics ?? []) {
  relicJapaneseByClass.set(relic.className, relic.japaneseName);
}

const cardName = new Map();
for (const card of codexRef.cards ?? []) {
  cardName.set(card.englishName, card.japaneseName);
}

const tierPrefix = {
  Kindly: "好意の",
  Devoted: "献身の",
  Beloved: "寵愛の",
};

const flavorText = "心が宿ったからといって無害になるわけではない。ただ、敵意は少し和らいでいる。";

const exactRelicDescriptions = new Map([
  ["Obtain 3 [gold]Apparition[/gold] cards. Lose [blue]{HpLoss}[/blue] Max HP.", "[gold]幻姿[/gold]を3枚獲得する。最大HPを[blue]{HpLoss}[/blue]失う。"],
  ["Obtain 3 [gold]Apparition[/gold] cards.", "[gold]幻姿[/gold]を3枚獲得する。"],
  ["Obtain [blue]{Curses}[/blue] random Curse. Obtain [blue]{Wishes}[/blue] [gold]Wish[/gold] cards.", "ランダムな呪いを[blue]{Curses}[/blue]枚獲得する。[gold]願い[/gold]を[blue]{Wishes}[/blue]枚獲得する。"],
  ["Choose 1 of [blue]{Options}[/blue] card bundles and obtain it.", "[blue]{Options}[/blue]組のカード束から1つ選び、獲得する。"],
  ["At the start of each turn, lose [blue]{Gold}[/blue] Gold and gain {Energy:energyIcons()}.", "各ターン開始時、[blue]{Gold}[/blue]ゴールドを失い、{Energy:energyIcons()}を得る。"],
  ["Gain {Energy:energyIcons()} at the start of each turn. Power cards that cost at least [blue]{PowerCostThreshold}[/blue] cost 1 more.", "各ターン開始時、{Energy:energyIcons()}を得る。コストが[blue]{PowerCostThreshold}[/blue]以上のパワーカードのコストが1増える。"],
  ["Gain {Energy:energyIcons()} at the start of each turn. Power cards do not cost more.", "各ターン開始時、{Energy:energyIcons()}を得る。パワーカードのコストは増えない。"],
  ["Lose [blue]{MaxHp}[/blue] Max HP. Transform a [gold]Strike[/gold] and a [gold]Defend[/gold].", "最大HPを[blue]{MaxHp}[/blue]失う。[gold]ストライク[/gold]1枚と[gold]防御[/gold]1枚を変化させる。"],
  ["Remove [blue]{Cards}[/blue] cards. Take [blue]{Damage}[/blue] damage.", "カードを[blue]{Cards}[/blue]枚削除する。[blue]{Damage}[/blue]ダメージを受ける。"],
  ["Remove [blue]{Cards}[/blue] cards. Obtain [gold]Folly[/gold].", "カードを[blue]{Cards}[/blue]枚削除する。[gold]愚行[/gold]を獲得する。"],
  ["Remove [blue]{Cards}[/blue] cards. Obtain no [gold]Folly[/gold].", "カードを[blue]{Cards}[/blue]枚削除する。[gold]愚行[/gold]は獲得しない。"],
  ["Transform [blue]{Cards}[/blue] card. Upgrade the transformed card.", "カードを[blue]{Cards}[/blue]枚変化させる。変化後のカードをアップグレードする。"],
  ["Transform [blue]{Cards}[/blue] cards. Upgrade the transformed cards.", "カードを[blue]{Cards}[/blue]枚変化させる。変化後のカードをアップグレードする。"],
  ["Remove [blue]{Cards}[/blue] card. Upgrade [blue]{Upgrades}[/blue] card.", "カードを[blue]{Cards}[/blue]枚削除する。カードを[blue]{Upgrades}[/blue]枚アップグレードする。"],
  ["Remove [blue]{Cards}[/blue] cards.", "カードを[blue]{Cards}[/blue]枚削除する。"],
  ["Gain [blue]{Gold}[/blue] Gold.", "[blue]{Gold}[/blue]ゴールドを得る。"],
  ["Upgrade [blue]{Cards}[/blue] cards.", "カードを[blue]{Cards}[/blue]枚アップグレードする。"],
  ["Choose 1 of [blue]{Options}[/blue] colorless cards to add to your deck.", "[blue]{Options}[/blue]枚の無色カードから1枚選び、デッキに加える。"],
  ["Choose 1 of [blue]{Options}[/blue] colorless cards to add to your deck. Upgrade it.", "[blue]{Options}[/blue]枚の無色カードから1枚選び、デッキに加える。それをアップグレードする。"],
  ["Choose 1 of [blue]{Options}[/blue] rare cards to add to your deck.", "[blue]{Options}[/blue]枚のレアカードから1枚選び、デッキに加える。"],
  ["Choose 1 of [blue]{Options}[/blue] rare cards to add to your deck. Upgrade it.", "[blue]{Options}[/blue]枚のレアカードから1枚選び、デッキに加える。それをアップグレードする。"],
  ["Choose 1 of [blue]{Options}[/blue] cards to add to your deck. Obtain [blue]{Potions}[/blue] potion.", "[blue]{Options}[/blue]枚のカードから1枚選び、デッキに加える。ポーションを[blue]{Potions}[/blue]個獲得する。"],
  ["Choose 1 of [blue]{Options}[/blue] cards to add to your deck. Obtain [blue]{Potions}[/blue] potions.", "[blue]{Options}[/blue]枚のカードから1枚選び、デッキに加える。ポーションを[blue]{Potions}[/blue]個獲得する。"],
  ["Gain [blue]{PotionSlots}[/blue] potion slot. Obtain [blue]{Potions}[/blue] potions.", "ポーションスロットを[blue]{PotionSlots}[/blue]個得る。ポーションを[blue]{Potions}[/blue]個獲得する。"],
  ["Gain [blue]{PotionSlots}[/blue] potion slots. Obtain [blue]{Potions}[/blue] potions.", "ポーションスロットを[blue]{PotionSlots}[/blue]個得る。ポーションを[blue]{Potions}[/blue]個獲得する。"],
  ["Obtain an [green]upgraded[/green] [gold]Neow's Fury[/gold].", "[green]アップグレード済み[/green]の[gold]ネオーの怒り[/gold]を1枚獲得する。"],
  ["Upgrade all Basic cards.", "すべての基本カードをアップグレードする。"],
  ["Gain [blue]{MaxHp}[/blue] Max HP.", "最大HPを[blue]{MaxHp}[/blue]得る。"],
  ["At Rest Sites, resting increases your Max HP by [blue]{MaxHp}[/blue].", "休憩地点で休憩すると、最大HPが[blue]{MaxHp}[/blue]増える。"],
  ["At the start of [gold]Elite[/gold] combats, draw [blue]{Cards}[/blue] additional cards and gain {Energy:energyIcons()}. Heal [blue]{Heal}[/blue] HP.", "[gold]エリート[/gold]戦開始時、追加でカードを[blue]{Cards}[/blue]枚引き、{Energy:energyIcons()}を得る。HPを[blue]{Heal}[/blue]回復する。"],
  ["Obtain [gold]Greed[/gold]. Gain [blue]{Gold}[/blue] Gold.", "[gold]強欲[/gold]を獲得する。[blue]{Gold}[/blue]ゴールドを得る。"],
  ["Choose 1 of [blue]{Cards}[/blue] rare cards to add to your deck. Upgrade it. Obtain [gold]Injury[/gold].", "[blue]{Cards}[/blue]枚のレアカードから1枚選び、デッキに加える。それをアップグレードする。[gold]負傷[/gold]を獲得する。"],
  ["Choose 1 of [blue]{Cards}[/blue] rare cards to add to your deck. Upgrade it.", "[blue]{Cards}[/blue]枚のレアカードから1枚選び、デッキに加える。それをアップグレードする。"],
  ["You may ignore paths [blue]{Rooms}[/blue] times.", "進路を[blue]{Rooms}[/blue]回無視できる。"],
  ["Choose [blue]{Cards}[/blue] card to imbue. Gain [blue]{PotionSlots}[/blue] potion slot. Obtain [blue]{Potions}[/blue] potion.", "カードを[blue]{Cards}[/blue]枚選び、注入する。ポーションスロットを[blue]{PotionSlots}[/blue]個得る。ポーションを[blue]{Potions}[/blue]個獲得する。"],
  ["Choose [blue]{Cards}[/blue] card to imbue. Gain [blue]{PotionSlots}[/blue] potion slots. Obtain [blue]{Potions}[/blue] potions.", "カードを[blue]{Cards}[/blue]枚選び、注入する。ポーションスロットを[blue]{PotionSlots}[/blue]個得る。ポーションを[blue]{Potions}[/blue]個獲得する。"],
  ["Choose cards from 5 rewards. Each reward contains [blue]{Options}[/blue] cards.", "5つの報酬からカードを選ぶ。各報酬には[blue]{Options}[/blue]枚のカードが含まれる。"],
  ["Upgrade [blue]{Cards}[/blue] random cards.", "ランダムなカードを[blue]{Cards}[/blue]枚アップグレードする。"],
  ["Obtain an [green]upgraded[/green] [gold]Apotheosis[/gold].", "[green]アップグレード済み[/green]の[gold]神格化[/gold]を1枚獲得する。"],
  ["At the start of each turn, gain [blue]{Block}[/blue] Block.", "各ターン開始時、[blue]{Block}[/blue]ブロックを得る。"],
  ["Whenever you defeat an Elite, upgrade [blue]{Cards}[/blue] random cards.", "エリートを倒すたび、ランダムなカードを[blue]{Cards}[/blue]枚アップグレードする。"],
  ["Choose [blue]{Cards}[/blue] cards to gain [gold]Instinct[/gold].", "カードを[blue]{Cards}[/blue]枚選び、[gold]本能[/gold]を付与する。"],
  ["Transform up to [blue]{Cards}[/blue] cards into [gold]Maul[/gold] cards.", "最大[blue]{Cards}[/blue]枚のカードを[gold]殴打[/gold]に変化させる。"],
  ["Draw [blue]{Cards}[/blue] additional cards each turn.", "各ターン、追加でカードを[blue]{Cards}[/blue]枚引く。"],
  ["If you ended your last turn with unspent Energy, gain {Energy:energyIcons()} next turn.", "前のターン終了時に未使用のエナジーがあった場合、次のターンに{Energy:energyIcons()}を得る。"],
  ["You may sacrifice card rewards. Every [blue]{Sacrifices}[/blue] sacrifices, obtain a relic.", "カード報酬を捧げることができる。[blue]{Sacrifices}[/blue]回捧げるたび、レリックを1つ獲得する。"],
  ["You may sacrifice card rewards. Every [blue]{Sacrifices}[/blue] sacrifice, obtain a relic.", "カード報酬を捧げることができる。[blue]{Sacrifices}[/blue]回捧げるたび、レリックを1つ獲得する。"],
  ["Whenever you play [blue]{Cards}[/blue] cards, draw [blue]{Draw}[/blue] card.", "カードを[blue]{Cards}[/blue]枚プレイするたび、カードを[blue]{Draw}[/blue]枚引く。"],
  ["Whenever you play [blue]{Cards}[/blue] cards, draw [blue]{Draw}[/blue] cards.", "カードを[blue]{Cards}[/blue]枚プレイするたび、カードを[blue]{Draw}[/blue]枚引く。"],
  ["The first [blue]{Uses}[/blue] cards you play each combat are played twice.", "各戦闘で最初にプレイする[blue]{Uses}[/blue]枚のカードは2回プレイされる。"],
  ["Choose 1 of [blue]{Options}[/blue] multiplayer cards to add to your deck.", "[blue]{Options}[/blue]枚のマルチプレイヤーカードから1枚選び、デッキに加える。"],
  ["Obtain [blue]{Cards}[/blue] [gold]Relax[/gold]+[blue]{UpgradeLevel}[/blue] card.", "[gold]リラックス[/gold]+[blue]{UpgradeLevel}[/blue]を[blue]{Cards}[/blue]枚獲得する。"],
  ["Obtain 1 [gold]Brightest Flame[/gold]. Gain [blue]{MaxHp}[/blue] Max HP.", "[gold]極光の炎[/gold]を1枚獲得する。最大HPを[blue]{MaxHp}[/blue]得る。"],
  ["Obtain an [green]upgraded[/green] [gold]Whistle[/gold].", "[green]アップグレード済み[/green]の[gold]ホイッスル[/gold]を1枚獲得する。"],
  ["Gain {Energy:energyIcons()} at the start of each turn. At the start of each combat, shuffle [blue]{Cards}[/blue] [gold]Dazed[/gold] into your [gold]Draw Pile[/gold].", "各ターン開始時、{Energy:energyIcons()}を得る。各戦闘開始時、[gold]山札[/gold]に[gold]めまい[/gold]を[blue]{Cards}[/blue]枚混ぜる。"],
  ["Add [blue]1[/blue] [red]Enthralled[/red] to your [gold]Deck[/gold]. Gain {Energy:energyIcons()} at the start of each turn. Gain [blue]{Gold}[/blue] [gold]Gold[/gold].", "[gold]デッキ[/gold]に[red]魅了[/red]を[blue]1[/blue]枚加える。各ターン開始時、{Energy:energyIcons()}を得る。[blue]{Gold}[/blue][gold]ゴールド[/gold]を得る。"],
  ["Gain {Energy:energyIcons()} at the start of each turn.", "各ターン開始時、{Energy:energyIcons()}を得る。"],
  ["Remove [blue]{Cards}[/blue] cards from your deck.", "デッキからカードを[blue]{Cards}[/blue]枚削除する。"],
  ["Obtain [blue]{Relics}[/blue] relics from Neow's possible rewards. Obtain [gold]Guilty[/gold].", "ネオーの候補報酬からレリックを[blue]{Relics}[/blue]個獲得する。[gold]罪悪感[/gold]を獲得する。"],
  ["Obtain [blue]{Relics}[/blue] relics from Neow's possible rewards.", "ネオーの候補報酬からレリックを[blue]{Relics}[/blue]個獲得する。"],
  ["Gain {Energy:energyIcons()} at the start of each turn. You cannot play more than [blue]{Cards}[/blue] cards per turn.", "各ターン開始時、{Energy:energyIcons()}を得る。1ターンに[blue]{Cards}[/blue]枚を超えるカードをプレイできない。"],
  ["Gain [blue]{PotionSlots}[/blue] Potion slots. Obtain [blue]{PotionSlots}[/blue] Potions.", "ポーションスロットを[blue]{PotionSlots}[/blue]個得る。ポーションを[blue]{PotionSlots}[/blue]個獲得する。"],
  ["Every [blue]{Combats}[/blue] normal combats, upgrade [blue]{Cards}[/blue] random cards in your deck.", "通常戦闘[blue]{Combats}[/blue]回ごとに、デッキ内のランダムなカードを[blue]{Cards}[/blue]枚アップグレードする。"],
  ["Every [blue]{Combats}[/blue] normal combats, upgrade [blue]{Cards}[/blue] random card in your deck.", "通常戦闘[blue]{Combats}[/blue]回ごとに、デッキ内のランダムなカードを[blue]{Cards}[/blue]枚アップグレードする。"],
  ["Choose [blue]{Cards}[/blue] cards in your deck. Give them [blue]{Swift}[/blue] [gold]Swift[/gold].", "デッキ内のカードを[blue]{Cards}[/blue]枚選ぶ。それらに[blue]{Swift}[/blue][gold]迅速[/gold]を付与する。"],
  ["At the start of each combat, add [blue]{Cards}[/blue] [gold]Luminesce[/gold]+[blue]{UpgradeLevel}[/blue] to your hand.", "各戦闘開始時、[gold]発光[/gold]+[blue]{UpgradeLevel}[/blue]を[blue]{Cards}[/blue]枚手札に加える。"],
  ["Give your [gold]Strikes[/gold] 1 [gold]Tezcatara's Ember[/gold]. Upgrade [blue]{Upgrades}[/blue] [gold]Strike[/gold].", "あなたの[gold]ストライク[/gold]に[gold]テスカタラの残り火[/gold]を1付与する。[gold]ストライク[/gold]を[blue]{Upgrades}[/blue]枚アップグレードする。"],
  ["Give your [gold]Strikes[/gold] 1 [gold]Tezcatara's Ember[/gold]. Upgrade [blue]{Upgrades}[/blue] [gold]Strikes[/gold].", "あなたの[gold]ストライク[/gold]に[gold]テスカタラの残り火[/gold]を1付与する。[gold]ストライク[/gold]を[blue]{Upgrades}[/blue]枚アップグレードする。"],
  ["Start each combat with an additional {Energy:energyIcons()}.", "各戦闘を追加の{Energy:energyIcons()}で開始する。"],
  ["At the start of each turn, add [blue]{Cards}[/blue] random Attacks to your hand. They cost 0 this turn.", "各ターン開始時、ランダムなアタックを[blue]{Cards}[/blue]枚手札に加える。それらはこのターン、コスト0。"],
  ["Obtain [gold]Pumpkin Candle[/gold]. Gain [blue]{Gold}[/blue] Gold.", "[gold]カボチャのキャンドル[/gold]を獲得する。[blue]{Gold}[/blue]ゴールドを得る。"],
  ["Obtain [blue]{Relics}[/blue] Shop relic.", "ショップレリックを[blue]{Relics}[/blue]個獲得する。"],
  ["Obtain [blue]{Relics}[/blue] Shop relic. Gain [blue]{Gold}[/blue] Gold.", "ショップレリックを[blue]{Relics}[/blue]個獲得する。[blue]{Gold}[/blue]ゴールドを得る。"],
  ["The next [blue]{Cards}[/blue] card rewards contain [green]upgraded[/green] cards. Prevent the first treasure chest.", "次の[blue]{Cards}[/blue]回のカード報酬には[green]アップグレード済み[/green]カードが含まれる。最初の宝箱を阻止する。"],
  ["Obtain [blue]{Relics}[/blue] relics. Add an [green]upgraded[/green] [gold]Strike[/gold] and [green]upgraded[/green] [gold]Defend[/gold] to your deck.", "レリックを[blue]{Relics}[/blue]個獲得する。[green]アップグレード済み[/green]の[gold]ストライク[/gold]と[green]アップグレード済み[/green]の[gold]防御[/gold]をデッキに加える。"],
  ["Lose [blue]{GoldLossPercent}[/blue]% of your Gold. The next card reward contains cards with [blue]{Glam}[/blue] [gold]Glam[/gold].", "ゴールドの[blue]{GoldLossPercent}[/blue]%を失う。次のカード報酬には[blue]{Glam}[/blue][gold]魅惑[/gold]を持つカードが含まれる。"],
  ["Transform all [gold]Strikes[/gold] and [gold]Defends[/gold]. Upgrade [blue]{Upgrades}[/blue] of the transformed cards.", "すべての[gold]ストライク[/gold]と[gold]防御[/gold]を変化させる。変化後のカードを[blue]{Upgrades}[/blue]枚アップグレードする。"],
  ["Remove [blue]{Cards}[/blue] cards from your deck. Every [blue]{ShuffleInterval}[/blue] shuffles, shuffle 1 [gold]Soot[/gold] into your draw pile.", "デッキからカードを[blue]{Cards}[/blue]枚削除する。[blue]{ShuffleInterval}[/blue]回シャッフルするたび、山札に[gold]煤[/gold]を1枚混ぜる。"],
  ["Choose 1 of [blue]{Relics}[/blue] Wax relics. Every [blue]{Combats}[/blue] combats, a Wax relic melts.", "[blue]{Relics}[/blue]個のロウのレリックから1つ選ぶ。[blue]{Combats}[/blue]戦ごとにロウのレリックが1つ溶ける。"],
  ["Receive [blue]{Cards}[/blue] card rewards from other characters. Each reward has [blue]{Options}[/blue] choices.", "他キャラクターのカード報酬を[blue]{Cards}[/blue]回受け取る。各報酬には[blue]{Options}[/blue]枚の選択肢がある。"],
  ["Gain {Energy:energyIcons()} at the start of each turn. Every [blue]{PotionInterval}[/blue]th time you would obtain a Potion, obtain it.", "各ターン開始時、{Energy:energyIcons()}を得る。ポーションを得るはずの[blue]{PotionInterval}[/blue]回ごとに、それを獲得する。"],
  ["Starting on turn [blue]{Turn}[/blue], gain {Energy:energyIcons()} at the start of each turn.", "[blue]{Turn}[/blue]ターン目以降、各ターン開始時に{Energy:energyIcons()}を得る。"],
  ["Remove [blue]{Cards}[/blue] card. Upgrade [blue]{Upgrades}[/blue] cards.", "カードを[blue]{Cards}[/blue]枚削除する。カードを[blue]{Upgrades}[/blue]枚アップグレードする。"],
  ["If you play [blue]{CardThreshold}[/blue] or fewer cards this turn, halve powered attack damage from enemies next turn.", "このターンにプレイしたカードが[blue]{CardThreshold}[/blue]枚以下なら、次のターン、敵の強化された攻撃ダメージを半減する。"],
  ["Transform [blue]{StarterCard}[/blue] into a [green]twice-upgraded[/green] [blue]{AncientCard}[/blue].", "[blue]{StarterCard}[/blue]を[green]2回アップグレード済み[/green]の[blue]{AncientCard}[/blue]に変化させる。"],
  ["Draw [blue]{Cards}[/blue] additional cards each turn. Obtain a random [red]Curse[/red].", "各ターン、追加でカードを[blue]{Cards}[/blue]枚引く。ランダムな[red]呪い[/red]を1枚獲得する。"],
  ["At the start of combat, choose 1 of [blue]{Cards}[/blue] cards to add to your hand. It has Retain.", "戦闘開始時、[blue]{Cards}[/blue]枚のカードから1枚選び、手札に加える。それは保留を持つ。"],
  ["At the start of combat, put a random Power from your draw pile or discard pile into your hand. It costs 0 this turn.", "戦闘開始時、山札または捨て札からランダムなパワーを手札に加える。それはこのターン、コスト0。"],
  ["Gain [blue]{MaxHp}[/blue] Max HP. The Act 1 Boss chest contains [blue]{Relics}[/blue] additional relics.", "最大HPを[blue]{MaxHp}[/blue]得る。第1章のボス宝箱には追加でレリックが[blue]{Relics}[/blue]個入っている。"],
  ["At the start of each turn, gain 1 Strength. After the first [blue]{SafeTurns}[/blue] turn, Exhaust 1 card from your draw pile.", "各ターン開始時、筋力を1得る。最初の[blue]{SafeTurns}[/blue]ターン後、山札からカードを1枚廃棄する。"],
  ["At the start of each turn, gain 1 Strength. After the first [blue]{SafeTurns}[/blue] turns, Exhaust 1 card from your draw pile.", "各ターン開始時、筋力を1得る。最初の[blue]{SafeTurns}[/blue]ターン後、山札からカードを1枚廃棄する。"],
]);

const ancientLinePools = {
  NEOW: {
    done: [
      ["な、何を…… そんな言葉、妙な意味に聞こえるぞ……", "好意…… 私にそのようなものを向ける者は少ない……", "驚かせるな…… 心臓などないのに、何かが揺れる……"],
      ["またその言葉を…… わざと私を困らせているのか……", "不快ではない…… いや、今のは忘れろ……", "今日はもう登らなくてもよい…… 疲れているように見える、それだけだ……"],
      ["その言葉を…… 待つようになってしまった…… 奇妙だ……", "疲れたなら休め…… 私のそばでよければ……", "そんなふうに言われると…… 私でさえ答えを失う……"],
      ["ここにいてよい…… 好きなだけ休んでいけ……", "そんな目で見るな…… いや、もう少しなら構わない……", "お前の好意はもう怖くない。ただ…… まだ慣れていないだけだ……"],
    ],
    talk: [
      ["また来たか…… お前の視線にはまだ慣れぬ。", "いつも唐突に現れる…… 何を求めている？", "休むがよい。まだ長居する理由は少ないだろうが……"],
      ["お前の足音を覚えてしまった…… ここが静かになるのは妙なものだ。", "来たのか。動揺などしていない…… ただ、少し早かっただけだ。", "今日もここで息を整えるなら、そうすればよい。"],
      ["待っていたわけではない…… だが、お前の到着は悪くない。", "しばらくここにいてよい。許そう。", "そんな顔で来るな…… 私でさえ言葉を失う。"],
      ["戻ったか。そうだ…… 来ると思っていた。", "ここにいろ…… 今日は私が先にお前の息を見守ろう。", "休む場所が必要なら、ここはもうお前のものだ。"],
    ],
  },
  OROBAS: {
    done: [
      ["もう終わり！？ オロバス、もっと話せる！ 次はもっと！", "行く！？ わかった！ でもちょっと寂しい…… ちょっと…… いっぱい！", "食べ物うまい！ 声もよかった！ また聞かせて！"],
      ["まだ話ある！ オロバス今日たのしかった。明日もたのしい！", "キミいなくなると静か。オロバス静か嫌い。でもまた来る！", "オロバス待つの得意！ だからまた来て。約束！"],
      ["もう行く！？ オロバス笑ってる…… でも中が少し空っぽ！", "今日の話、短い！ 次は長く。すごく長く！ 忘れない！", "足音が遠くなると、腹じゃなく胸が空く。ヘン！"],
      ["行くな…… いや、行くなら行け。でも戻れ。約束！", "今日いっぱい笑った…… キミいないと笑いがどこ行くかわからない……", "次はいっぱい話す！ もっと！ もっと一緒にいる…… 約束！"],
    ],
    talk: [
      ["来た来た！ 今日は話す！ 食べ物あればなお良し！", "においでわかった。キミ来た！ 退屈じゃない！", "お腹すいた！ キミ来た！ どっちもいい！ 長くいるともっといい！"],
      ["来た来た！ 今日はいっぱい話す！ もっと！", "キミ来ると部屋ひろい。音ふえる。オロバス好き！", "食べ物なくてもいい。今日はキミの話を食べる！"],
      ["足音、先に聞こえた！ それで笑った！ 来る前から笑った！", "今日長くいる？ オロバス話いっぱい集めた！", "キミ、いいもの…… 食べ物より長くあったかい！ だから少し怖くて、よい！"],
      ["来た来た！ 今日はいっぱい話す！ もっと！ 長くいる！", "隣あけておいた…… キミの場所！ 長く空くと胸がうるさい……", "ここにいて！ 楽しい話から始める。寂しい話はキミが遅く帰る時だけ！"],
    ],
  },
  NONUPEIPE: {
    done: [
      ["あら…… いい髪を見る目があるのね？", "そう…… この艶、簡単に出せるものじゃないのよ。", "ありがと…… 実はあたしも、この髪は気に入ってるの。"],
      ["また髪を見に来たの？ ふふ、正直な子ね。", "今日はもっと柔らかそうに見える？ 近くで見ればわかるかもね……", "褒められると、また梳かしたくなるわ…… 変なの。"],
      ["あたしの髪が綺麗なのは本当だけど…… あなたに言われるのは好きよ。", "触ってみたい？ 今日は…… 少しだけなら。", "髪を褒めるふりをして、あたしを見ているでしょ。気づいてるわ。"],
      ["そんなにこの髪が好きなら、もう少し近くにいなさい。", "あなたの指の下でほどけるのも…… 今日は悪くないかも。", "もう一度、綺麗だって言って。あなたの声で聞きたいの。"],
    ],
    talk: [
      ["来たのね…… また最初に髪を見てる？", "少し乱れてる？ それとも、かえっていい感じ？", "その視線…… 隠す気があまりなさそうね。"],
      ["今日はもっと輝いてるでしょ？ 知ってるわ。", "少し念入りに梳かしたの…… あなたが来るかもと思って。", "もっと近くで見てもいいわ。まだ触るのはだめ。"],
      ["褒める準備はできた？ あたしは聞く準備ができてるわ。", "あなたが見ると、妙に輝きが増す気がするの。", "今日は近くに来てもいいわよ。髪を見ているだけならね。"],
      ["あなたの手でほどけても、また梳かせばいいだけよ。", "あたしの髪が一番綺麗だって、もう一度言ってくれる？", "いらっしゃい…… 今日はよく見えるように下ろしておいたの。"],
    ],
  },
  PAEL: {
    done: [
      ["美しい……？ この裂けたところを見ながら、そう言うのか。", "私の表面はいつも剥がれ落ちる…… 褒めるものも、いずれ消える。", "お前の視線は奇妙だ。嫌悪ではなく、好奇心。"],
      ["また言いに来たのか。私の傷が好ましいという、その奇妙な主張を。", "お前が見ている間は、傷が少し醜くなくなる。", "欠片まで美しいと言うのか。理解できない。手元に置いておきたくなる。"],
      ["私が崩れても、お前はその欠片まで綺麗だと言うのだろう。", "近くへ来い。お前の目に映る私を見たい。", "裂けた場所を見ても逃げない…… 覚えておく。"],
      ["お前が美しいと呼ぶものが私なら、少しは完全になれるのかもしれない。", "見続けてくれ。その目で私を繋ぎ止めてくれ。", "痛い。だが綺麗だと言われると…… 痛みまで甘くなる。"],
    ],
    talk: [
      ["また見に来たのか…… 崩れかけたこの表面を。", "お前の目は逃げない…… まだ理由がわからない。", "美しいと言ったのが本気だったのか、何度も確かめてしまう。"],
      ["お前が来ると、傷が静かになる。", "落ちた欠片でさえ、お前の前では少し惨めでなくなる。", "今日は私のすべてを見に来たのか。"],
      ["お前の視線のために、形を保とうとしている。", "お前が綺麗だと言った場所は、まだここにある。", "近くへ来い。お前の目に映る私を見たい。"],
      ["来たのなら、私を見ろ…… 散らばらないように。", "美しいと言われると、もう少し耐えられる。", "お前の視線の下では、私の欠片も少し寂しくない。"],
    ],
  },
  DARV: {
    done: [
      ["でしょう？ 綺麗でしょ？ わかってくれると思ってた！", "まずこの棚から！ ここで光ってるものは全部、私が最初に見つけたの！", "触っちゃだめ。褒めるのは許すわ。たくさんね！"],
      ["また褒めに来たの？ ふふ、今日は奥の展示も見せてあげる。", "あなたが好きそうなもの、取っておいたの。褒める準備はいい？", "私のコレクションを理解する人は珍しいの。だからあなたも…… 少し珍しいわ。"],
      ["うん、私もそう思う。これは完璧。あなたが言うと、もっと完璧。", "これは誰にも見せてないの…… でもあなたは褒め方をわかってる。", "もっと近くに来て。感心してる顔も見たいの。"],
      ["私の一番綺麗なものを見せてあげる。……鏡じゃないわ。あなたを見るために出したの。", "宝物はしまっておけるけど、あなたはどこかへ行ってしまう。だからもっと見たくなるの。", "一番大事なものは譲れない。もう決めたの。あなたは私のコレクションの中心よ。"],
    ],
    talk: [
      ["来たの？ どの棚から褒めたい？", "あのきらめきを見て！ 私も完璧だと思う！", "触っちゃだめ。大きく驚くのはいいわ！"],
      ["あなたが好きそうなものを前に出しておいたの！ 賢いでしょ？", "うん、この宝物が一番だと思う。あなたもそうでしょ？", "今日は特別展示よ。お客さんはあなただけ！"],
      ["その驚いた顔も…… コレクションに加えたいくらい。", "これは誰にも見せたことがないの。あなたの褒め言葉が一番好き。", "宝物も綺麗だけど、あなたが驚く瞬間も珍しいのよ。"],
      ["来た！ 一番よく見える場所を空けておいたわ。", "今日の宝物はあなた。あっ、連れて行くって意味じゃないから！", "コレクションの中心にあなたの場所を作ったの。変だけど、本当よ。"],
    ],
  },
  TEZCATARA: {
    done: [
      ["わ、私みたいなおばあちゃんのどこがいいのかしら……", "からかわないで…… 皺まで可愛いだなんて、変なことを言う子ね。", "こんな老いた顔を見つめられたら、照れてしまうわ。"],
      ["また来たの？ このおばあちゃんの何がいいのかしら……", "可愛いなんて言わないで。お茶を注ぐ手が震えてしまうわ。", "髪は整っているかしら？ いいえ、あなたの言葉を気にしたわけじゃないのよ。"],
      ["老いた顔に美しさを見つけるなんて、変わった子ね。", "今日はもう少し長くいなさい。褒め言葉を…… もう少しだけ聞きたいの。", "そんなふうに見られると、今でも照れてしまうの。年を取っても鈍らないものはあるのね。"],
      ["このおばあちゃんがあなたには美しく見えるなら…… 戻ってくるたびに笑ってあげるわ。", "行かないでと言ったら困らせるでしょうね。でも…… もう少しだけ顔を見ていて。", "綺麗だと言われると、今でも赤くなるの。愚かな老いぼれの心ね。"],
    ],
    talk: [
      ["また来たの？ 老いた顔を見て何になるのかしら……", "お茶をお飲みなさい…… あまり長く褒めないで。", "そんな顔をされたら、皺が余計に目立ってしまうわ。"],
      ["髪は整っているかしら？ ただ聞いただけよ。", "可愛いと言われるのには、まだ慣れないの。", "あなたが来るかもと思ってお茶を温めたの。顔を見ないでちょうだい。"],
      ["またそんなことを言うつもりなら、ゆっくり言ってちょうだい。", "あなたの目には、老いた顔もあたたかく見えるのね…… 不思議。", "もう少しいなさい。褒め言葉のためではないわ。"],
      ["来たのね。今日は顔を隠さないわ。", "綺麗だと言われるのはまだ恥ずかしい…… でも聞きたいの。", "あなたに見えている私がそう悪くないなら、もう少し笑ってみるわ。"],
    ],
  },
  VAKUU: {
    done: [
      ["え？ も、もう行くのですか！？ それだけですか？ いいでしょう、それだけなら……！", "離れなさい！ いえ、そんなに早くではなく…… 今は私を嫌っていませんよね！？", "寝台は契約外です！ ですから…… もう一度確認が必要です。今すぐに！"],
      ["もう立つのですか……？ 私は…… 私では足りませんでしたか！？ 条項を追加します！", "あなたが眠った後も残っていたのは監督のためです！ ……あなたが去らないか監督するために！", "近づかないでください！ 近づかれると崩れます…… でも離れられるともっと崩れます！"],
      ["待ちなさい、なぜ黙って去るのです！？ 私が何を間違えましたか？ 言ってください、直します！", "今日はなぜこんなに短いのです……？ 私のせいですか？ 罰しているのですか！？", "あなたのぬくもりが消えると、手が震える…… 契約書も、自分自身も持てません！"],
      ["お、お願いです、行かないで…… 足りないところがあれば全部直します！ すべてあなたの望む通りに！", "契約書に署名します…… いえ、契約など不要です！ 見捨てないと言ってください！", "あなたのいない寝台は嫌いです…… 嫌い、嫌いです！ 今夜、私を一人にしないでください！"],
    ],
    talk: [
      ["来ましたね…… いえ、なぜ寝台を見るのです！ 何をするつもりですか！", "誤解しないでください！ 動揺などしていません…… また去るのか確認していただけです！", "契約書は準備済みです！ 寝台は未準備…… いや、準備しましたか？ しましたっけ？"],
      ["また来たのですね。契約の続きですか？ それとも…… いえ、何でもありません！", "嫌うならはっきり嫌いと言いなさい！ ……あまり強くは言わないでください。", "あなたが近くにいると条文が読めません。これは重大な業務妨害です。"],
      ["遅いです。待ってなどいませんが、遅いです。", "その目は何ですか。私を責める目ですね？ もっと見ないで…… いえ、少しだけ。", "契約条件を変えましょう。あなたが帰る時は、必ず戻ると書くのです。"],
      ["来てくれましたね…… 今日は、少しだけそばにいてください。", "契約は必要ありません。あなたがいるなら、それで十分…… いえ、今のは忘れなさい！", "私を嫌っているなら、どうしてこんなに優しくするのですか…… ずるい人ですね。"],
    ],
  },
  TANX: {
    done: [
      ["来たな！ またオレに挑みに来たのか？ ハッ、それでこそ面白い！！", "弱すぎる！ だが見込みはある！ もっと武器を持て！！", "逃げるな！ いや、よく来た！ なら戦え！！", "いい目だ！ その目で武器を選べ！！"],
      ["少しは強くなったか！？ 見せてみろ！！", "オレは待っていたぞ！ 武器も待っていた！！", "その構え、悪くない！ だがまだ足りん！！", "もっと吠えろ！ もっと振れ！ もっと戦え！！"],
      ["ハッハァ！ その気迫、気に入ったぞ！！", "お前が来ると武器どもが騒ぐ！ いい戦いの匂いだ！！", "強くなったな！ まだオレには届かんがな！！", "今日も乱闘だ！ 文句は聞かん！！"],
      ["来たか、相棒！ 最高の戦いを始めるぞ！！", "お前のために一番強い武器を残しておいた！！", "勝っても負けても武器を持っていけ！ そしてまた来い！！", "オレはずっと待っていた！ さあ、戦ろうぜ！！"],
    ],
    talk: [
      ["来たな！ 今日はどの武器で戦う！？", "弱い！ だが前よりマシだ！！", "武器を見ろ！ 全部強いぞ！！", "まず構えろ！ 話はそれからだ！！"],
      ["いい足音だ！ 戦う気だな！？", "その目、気に入った！ もっと強くなれ！！", "今日は新しい武器を見せてやる！！", "オレと戦え！ それが一番早い！！"],
      ["お前のために武器を磨いておいたぞ！！", "強さは武器だけじゃねぇ！ だが武器は多いほどいい！！", "いいぞ、その腕だ！ もっと振れ！！", "オレの血が騒ぐ！ さあ始めるぞ！！"],
      ["待っていたぞ！ 最高の武器と最高の戦いだ！！", "お前が来ると退屈が吹き飛ぶ！！", "今日は勝つまで帰すか！ いや、負けても帰すな！！", "相棒！ 戦って笑って、また戦うぞ！！"],
    ],
  },
};

const ancientDescriptions = {
  "Obtain {Relic1} and {Relic2}. NL The conversation continues afterward.": "{Relic1}と{Relic2}を獲得する。NL その後、会話は続く。",
  "Obtained {Relic1} and {Relic2}. NL NL The conversation continues.": "{Relic1}と{Relic2}を獲得した。NL NL 会話は続く。",
};

fs.mkdirSync(outDir, { recursive: true });
writeJson(path.join(outDir, "ancients.json"), localizeAncients());
writeJson(path.join(outDir, "relics.json"), localizeRelics());

function localizeAncients() {
  const out = {};
  for (const [key, value] of Object.entries(engAncients)) {
    const ancient = key.split(".")[0];
    if (key.includes(".ANCIENT_AFFECTION_BOND.title")) {
      out[key] = bondTitles[ancient] ?? value;
    } else if (key.includes(".ANCIENT_AFFECTION_RELICS.title")) {
      out[key] = "好意のしるしを受け取る。";
    } else if (key.endsWith(".title") && ancientNames[ancient]) {
      out[key] = ancientNames[ancient];
    } else if (key.endsWith(".dialogue.next") || key.endsWith(".next")) {
      out[key] = "……";
    } else if (key.includes(".ANCIENT_AFFECTION_BOND.description") && key.includes(".INITIAL.")) {
      out[key] = `${ancientNames[ancient] ?? ancient}のランダムなレリックを1つ獲得する。${ancientNames[ancient] ?? ancient}への好感度が上昇する。`;
    } else if (key.includes(".ANCIENT_AFFECTION_BOND.description") && key.includes(".DONE.")) {
      out[key] = `${bondDone[ancient] ?? ""} NL NL [gold]{Relic}[/gold]を獲得した。NL NL [gold]${ancientNames[ancient] ?? ancient} 好感度: {Affinity}/100[/gold] NL [gold]+{AffinityGain}[/gold]`;
    } else if (ancientDescriptions.hasOwnProperty(value)) {
      out[key] = ancientDescriptions[value];
    } else if (key.includes(".dialogue.") || key.includes(".talk.affection.")) {
      out[key] = localizeAncientDialogue(key, value);
    } else {
      out[key] = value;
    }
  }
  return out;
}

function localizeRelics() {
  const out = {};
  const missingDescriptions = [];
  for (const [key, value] of Object.entries(engRelics)) {
    if (key.endsWith(".title")) {
      out[key] = localizeRelicTitle(value, key);
    } else if (key.endsWith(".flavor")) {
      out[key] = flavorText;
    } else if (key.endsWith(".description") || key.endsWith(".eventDescription")) {
      if (!exactRelicDescriptions.has(value)) {
        missingDescriptions.push({ key, value });
        out[key] = value;
      } else {
        out[key] = exactRelicDescriptions.get(value);
      }
    } else if (key === "PANDORAS_BOX.infoText") {
      out[key] = "変化したカード";
    } else {
      out[key] = value;
    }
  }

  if (missingDescriptions.length > 0) {
    console.error("Missing Japanese relic description mappings:");
    for (const row of missingDescriptions) {
      console.error(`${row.key}: ${row.value}`);
    }
    process.exitCode = 1;
  }
  return out;
}

function localizeRelicTitle(value, key) {
  const tier = value.match(/^(Kindly|Devoted|Beloved) (.+)$/);
  if (tier) {
    const baseClass = key.replace(/^(Kindly|Devoted|Beloved)/, "").replace(/\.title$/, "");
    const baseName = relicJapaneseByClass.get(baseClass) ?? tier[2];
    return `${tierPrefix[tier[1]]}${baseName}`;
  }

  if (value === "Kindly {Relic}") return "好意の{Relic}";
  if (value === "Devoted {Relic}") return "献身の{Relic}";
  if (value === "Beloved {Relic}") return "寵愛の{Relic}";
  return value;
}

function localizeAncientDialogue(key, fallback) {
  const ancient = key.split(".")[0];
  const pool = ancientLinePools[ancient];
  if (!pool) return fallback;
  const isTalk = key.includes(".talk.affection.");
  const match = key.match(/(?:dialogue|affection)\.(\d+)\.(\d+)\.ancient$/);
  if (!match) return fallback;
  const tier = Number(match[1]);
  const variant = Number(match[2]);
  const lines = pool[isTalk ? "talk" : "done"];
  return lines?.[tier]?.[variant] ?? fallback;
}

function readJson(file) {
  return JSON.parse(fs.readFileSync(file, "utf8"));
}

function writeJson(file, data) {
  fs.writeFileSync(file, `${JSON.stringify(data, null, 2)}\n`, "utf8");
}
