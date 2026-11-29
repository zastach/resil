import { createHash, timingSafeEqual } from 'node:crypto';
import type { FastifyRequest, FastifyReply } from 'fastify';
const digest = (value: string) => createHash('sha256').update(value).digest();
export async function runtimeGuard(req: FastifyRequest, res: FastifyReply) {
  const secret = process.env.RESIL_ITEM_RUNTIME_TOKEN;
  if (
    !secret ||
    secret.length < 32 ||
    !timingSafeEqual(digest(req.headers.authorization ?? ''), digest('Bearer ' + secret))
  )
    return res.code(401).send({ error: 'Runtime authentication required' });
}
