import Button from '../components/ui/Button';
import Card from '../components/ui/Card';
import Modal from '../components/ui/Modal';
import StepCard from '../components/game/StepCard';

export default function RulesPage({ onClose }: { onClose: () => void }) {
  return <Modal titleId="rules-title" onClose={onClose} className="rules-modal">
    <div className="rules-heading"><span className="eyebrow">OYUN QAYDALARI</span><h2 id="rules-title">Futbol biliyini sına</h2><p>Oyununu seç, düzgün cavablarla xal topla və nəticəni tarixçəndə izlə.</p></div>
    <div className="rules-steps">
      <StepCard number="01" title="Otaq yarat və ya qoşul" description="Qələbə xalını və hər mərhələnin vaxtını seç. Otaq kodunu dostunla paylaş." />
      <StepCard number="02" title="Fərqli klublar seçin" description="Hər raundda hər oyunçu bir klub seçir. Əvvəlki raundun klubu dərhal təkrarlana bilməz." />
      <StepCard number="03" title="Ortaq futbolçunu tap" description="Hər iki klubda oynamış futbolçunun adını yaz və ya təkliflərdən seç. İlk düzgün cavab raund xalını qazanır." />
    </div>
    <Card className="rules-scoring" padding="md"><span className="eyebrow">OYUNLAR VƏ REJİMLƏR</span><p>“Ortaq futbolçunu tap” oyununda Klub cütü rejimində klubları siz seçirsiniz, Təsadüfi 5 klub rejimində server uyğun beş klub təqdim edir. Sağ qalma rejimində tək oynayırsan: düzgün cavab xal qazandırır, səhv cavab oyunu bitirir. “Futbolçunu tanı” rejimində sistem təsadüfi futbolçu seçir və onun karyera klublarını seçilmiş interval ilə köhnədən yeniyə açır. Futbolçunun adını yazıb “Cavabı yoxla” düyməsinə bas. Birinci klub açıldıqdan sonra tez cavab vermək daha çox xal gətirir: 1 klubda 5, 2 klubda 4, 3 klubda 3, sonrakı hallarda ən azı 1 xal. Səhv cavab oyunu bitirmir. Tək oyunda 10 raund, otaqda 3 raund oynanılır.</p></Card>
    <Card className="rules-scoring" padding="md"><span className="eyebrow">LİQA SEÇİMİ</span><p>Rejim dəstəkləyirsə, Global, Top 5 liqa və ya bir xüsusi liqa seçə bilərsən. Klub və futbolçu məlumatları tətbiqin bazasından gəlir.</p></Card>
    <Card className="rules-scoring" padding="md"><span className="eyebrow">XAL QAZANMA</span><p>Hər raundun ilk düzgün cavabı bir xal qazandırır. Seçilmiş qələbə xalına çatan oyunçu qalib olur. Eyni futbolçu bir oyunda ikinci dəfə qəbul edilmir.</p></Card>
    <div className="rules-faq"><h3>Tez-tez verilən suallar</h3>
      <details><summary>Cavab vaxtı bitəndə nə baş verir?</summary><p>Klub cütü oyununda raund xalsız bitir və hər iki oyunçu yeni klublar seçir. “Futbolçunu tanı” rejimində növbəti təsadüfi futbolçu açılır.</p></details>
      <details><summary>Oyunçu adı tapılmasa necə?</summary><p>Başqa yazılışla axtar. Nəticələr bazadakı oyunçu adları və karyera məlumatlarına əsaslanır.</p></details>
      <details><summary>Oyundan çıxa bilərəm?</summary><p>Oyunda “Təslim ol” düyməsi ilə məğlubiyyəti qəbul edə bilərsən.</p></details>
    </div>
    <Button onClick={onClose} className="rules-close">Başa düşdüm</Button>
  </Modal>;
}
