import { clsx, type ClassValue } from "clsx";
import { twMerge } from "tailwind-merge";

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

/** Router and query errors are typed `unknown`; this narrows them to display text. */
export function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}
