"use client";

import { useRef, useState, type FormEvent } from "react";
import { ApiError, messageOf } from "@/lib/api";
import { Connecting } from "./Connecting";
import { ErrorMessage } from "./ErrorMessage";
import { TextField } from "./TextField";

/** The name is the field's name in the API, so the API's messages find their field. */
export type Field = {
  name: string;
  label: string;
  type: "text" | "tel" | "password";
  autoComplete: string;
  inputMode?: "numeric" | "decimal";
};

type Props = {
  fields: Field[];
  submitLabel: string;
  /** Sends the form and opens the next page. What it throws is shown in the form. */
  onSubmit: (values: Record<string, string>) => Promise<void>;
};

/** A form that the API checks. It shows each message at its field, and keeps what the user typed. */
export function ApiForm({ fields, submitLabel, onSubmit }: Props) {
  const form = useRef<HTMLFormElement>(null);
  const [isSending, setIsSending] = useState(false);
  const [fieldMessages, setFieldMessages] = useState<Record<string, string>>({});
  const [message, setMessage] = useState<string>();

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const typed = new FormData(event.currentTarget);
    setIsSending(true);
    setFieldMessages({});
    setMessage(undefined);
    try {
      // The button stays off after a success, because the next page is opening.
      await onSubmit(Object.fromEntries(fields.map(({ name }) => [name, String(typed.get(name))])));
    } catch (error) {
      const found = error instanceof ApiError ? error.fieldMessages : {};
      const firstWrong = fields.find(({ name }) => name in found);
      setFieldMessages(found);
      setMessage(firstWrong ? undefined : messageOf(error));
      setIsSending(false);
      if (firstWrong) {
        form.current?.querySelector<HTMLInputElement>(`[name="${firstWrong.name}"]`)?.focus();
      }
    }
  };

  return (
    <form ref={form} onSubmit={submit} noValidate className="grid gap-5">
      {fields.map((field) => (
        <TextField key={field.name} {...field} error={fieldMessages[field.name]} />
      ))}
      {message && <ErrorMessage>{message}</ErrorMessage>}
      <div>
        <button
          type="submit"
          disabled={isSending}
          className="w-full rounded-md bg-petrol px-6 py-3 text-lg font-bold text-white hover:bg-petrol-deep disabled:opacity-60"
        >
          {submitLabel}
        </button>
        <Connecting isWaiting={isSending} className="mt-3 empty:mt-0" />
      </div>
    </form>
  );
}
