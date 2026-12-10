import { CONTROLS } from "@/lib/site-config";

export default function ControlKeys({
  className,
  rowClassName,
  capsClassName,
  extra = [],
}: {
  className?: string;
  rowClassName?: string;
  capsClassName?: string;
  extra?: { keys: string[]; label: string }[];
}) {
  return (
    <div className={className}>
      {[...CONTROLS, ...extra].map((control) => (
        <div className={rowClassName} key={control.label}>
          <span className={capsClassName}>
            {control.keys.map((key) => <kbd key={key}>{key}</kbd>)}
          </span>
          {control.label}
        </div>
      ))}
    </div>
  );
}
