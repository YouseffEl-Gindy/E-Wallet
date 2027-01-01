import { useId, type ComponentProps } from "react";

type Props = Omit<ComponentProps<"input">, "id"> & { label: string; error?: string };

export function TextField({ label, error, ...input }: Props) {
  const id = useId();
  return (
    <div className="grid gap-1.5">
      <label htmlFor={id} className="font-semibold">
        {label}
      </label>
      <input
        {...input}
        id={id}
        aria-invalid={error !== undefined}
        aria-describedby={error && `${id}-error`}
        className="rounded-md border border-petrol/40 bg-white px-4 py-3 text-lg tabular-nums aria-invalid:border-alarm aria-invalid:bg-alarm-soft"
      />
      {error && (
        <p id={`${id}-error`} className="text-sm font-semibold text-alarm">
          {error}
        </p>
      )}
    </div>
  );
}
