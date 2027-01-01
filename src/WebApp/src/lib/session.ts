import { get, isLoggedOut, post } from "./api";

export type Role = "Customer" | "Branch" | "Admin";

/** The user name is a customer's phone number, a branch's code, or the admin's user name. */
export type Me = { userName: string; role: Role };

export const areaOf: Record<Role, string> = { Customer: "/customer", Branch: "/branch", Admin: "/admin" };

export const loginPageOf: Record<Role, string> = { Customer: "/login", Branch: "/staff/login", Admin: "/staff/login" };

export const getMe = () => get<Me>("/api/me");

/** Customers and staff each have their own login, which refuses the others (PRD-007 AU-12). */
export type LoginAddress = "/api/login" | "/api/staff/login";

/** Logs in, and returns the address of the user's own area. */
export async function logIn(address: LoginAddress, details: Record<string, string>): Promise<string> {
  await post(address, details);
  return areaOf[(await getMe()).role];
}

export async function logOut(): Promise<void> {
  try {
    await post("/api/logout");
  } catch (error) {
    // The session had already ended, for example by a logout on another device.
    if (!isLoggedOut(error)) {
      throw error;
    }
  }
}
