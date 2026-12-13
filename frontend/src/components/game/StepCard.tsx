interface Props { number: string; title: string; description: string }

export default function StepCard({ number, title, description }: Props) {
  return <article className="step-card"><span className="step-number">{number}</span><div><h3>{title}</h3><p>{description}</p></div></article>;
}
