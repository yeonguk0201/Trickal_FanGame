// Library-background banner at the top of every tab except home. The header fades in over it ([data-fade]).
export default function PageBanner({
  ribbon,
  title,
  description,
  children,
}: {
  ribbon?: string;
  title: React.ReactNode;
  description?: React.ReactNode;
  children?: React.ReactNode;
}) {
  return (
    <section className="banner" data-fade>
      {ribbon && <span className="ribbon">{ribbon}</span>}
      <h1>{title}</h1>
      {description && <p>{description}</p>}
      {children}
    </section>
  );
}
